# Ocelot API Gateway 筆記

## 目錄

1. [Ocelot 是什麼](#1-ocelot-是什麼)
2. [核心原理](#2-核心原理)
3. [整體架構圖](#3-整體架構圖)
4. [安裝與專案設定](#4-安裝與專案設定)
5. [Program.cs 設定說明](#5-programcs-設定說明)
6. [ocelot.json 完整結構](#6-ocelotjson-完整結構)
7. [Route 路由設定詳解](#7-route-路由設定詳解)
8. [SwaggerEndPoints 設定詳解](#8-swaggerendpoints-設定詳解)
9. [GlobalConfiguration 全域設定](#9-globalconfiguration-全域設定)
10. [請求處理流程](#10-請求處理流程)
11. [本專案完整範例對照](#11-本專案完整範例對照)
12. [常見問題與踩坑紀錄](#12-常見問題與踩坑紀錄)

---

## 1. Ocelot 是什麼

**Ocelot** 是一個用 .NET 實作的輕量級 **API Gateway**（API 閘道）。
它的定位是作為微服務架構中的「統一入口」，讓外部 Client 只需要知道 Gateway 的位址，
由 Gateway 根據路由規則將請求轉發到對應的下游微服務。

### 主要功能

| 功能 | 說明 |
|------|------|
| **路由轉發 (Routing)** | 根據 URL 路徑比對規則，將請求轉發到正確的下游服務 |
| **負載平衡 (Load Balancing)** | 同一服務有多個實例時，自動分配流量 |
| **速率限制 (Rate Limiting)** | 限制 Client 在一段時間內的請求次數 |
| **認證授權 (Auth)** | 統一在 Gateway 層做 JWT / OAuth 驗證 |
| **服務發現 (Service Discovery)** | 整合 Consul 等服務發現工具 |
| **請求聚合 (Aggregation)** | 將多個下游請求合成一個回應 |

---

## 2. 核心原理

Ocelot 的核心就是一條 **中介軟體管線 (Middleware Pipeline)**：

```
Client 請求
    ↓
┌─────────────────────────────────┐
│  ASP.NET Core Middleware (前段)  │  ← Swagger UI、靜態檔等
├─────────────────────────────────┤
│  Ocelot Middleware              │
│  ┌────────────────────────────┐ │
│  │ 1. 路由比對                │ │  ← 用 UpstreamPathTemplate 比對請求路徑
│  │ 2. 認證 / 授權            │ │
│  │ 3. 速率限制               │ │
│  │ 4. 請求轉換               │ │  ← 將 Upstream 路徑轉為 Downstream 路徑
│  │ 5. 轉發到下游服務         │ │  ← 使用 DownstreamScheme + HostAndPorts
│  │ 6. 回傳下游回應給 Client  │ │
│  └────────────────────────────┘ │
└─────────────────────────────────┘
```

### 兩個關鍵概念

| 術語 | 意義 | 範例 |
|------|------|------|
| **Upstream** | Client → Gateway 的那一段（對外暴露的路徑） | `GET http://localhost:5000/api/orders/1` |
| **Downstream** | Gateway → 微服務的那一段（實際轉發的路徑） | `GET http://localhost:5201/api/orders/1` |

Ocelot **不處理商業邏輯**，它只做「接收 → 比對 → 轉發 → 回傳」。

---

## 3. 整體架構圖

本專案的服務佈局：

```
                     ┌──────────────────────────────────┐
  瀏覽器 / Client    │      OcelotGateway (port 5000)   │
                     │                                  │
  GET /api/v1/xxx ──▶│  Route: /api/v1/{everything}     │──▶ ApiVersioningDemo (port 5200)
  GET /api/v2/xxx ──▶│  Route: /api/v2/{everything}     │──▶ ApiVersioningDemo (port 5200)
  GET /api/orders/ ─▶│  Route: /api/orders/{everything} │──▶ OrderService      (port 5201)
  GET /api/users/  ─▶│  Route: /api/users/{everything}  │──▶ UserService       (port 5202)
                     │                                  │
  GET /swagger     ─▶│  MMLib.SwaggerForOcelot          │──▶ 聚合所有下游 swagger.json
                     └──────────────────────────────────┘
```

---

## 4. 安裝與專案設定

### 4.1 安裝套件

```bash
# Gateway 專案
dotnet add package Ocelot                    # API Gateway 核心
dotnet add package MMLib.SwaggerForOcelot     # 聚合下游 Swagger 文件
```

本專案使用版本：

| 套件 | 版本 | 用途 |
|------|------|------|
| `Ocelot` | 24.1.0 | Gateway 路由核心 |
| `MMLib.SwaggerForOcelot` | 10.0.0 | 在 Gateway Swagger UI 聚合所有下游 API 文件 |

### 4.2 csproj 設定

```xml
<ItemGroup>
  <PackageReference Include="MMLib.SwaggerForOcelot" Version="10.0.0" />
  <PackageReference Include="Ocelot" Version="24.1.0" />
</ItemGroup>

<!-- 確保 ocelot.json 會被複製到輸出目錄 -->
<ItemGroup>
  <None Update="ocelot.json">
    <CopyToOutputDirectory>Always</CopyToOutputDirectory>
  </None>
</ItemGroup>
```

### 4.3 launchSettings.json

```json
{
  "profiles": {
    "http": {
      "commandName": "Project",
      "applicationUrl": "http://localhost:5000",
      "launchUrl": "swagger",
      "environmentVariables": {
        "ASPNETCORE_ENVIRONMENT": "Development"
      }
    }
  }
}
```

---

## 5. Program.cs 設定說明

Gateway 的 `Program.cs` 只需要以下幾個步驟：

```csharp
using MMLib.SwaggerForOcelot.DependencyInjection;
using Ocelot.DependencyInjection;
using Ocelot.Middleware;

var builder = WebApplication.CreateBuilder(args);

// ── 步驟 1：載入 ocelot.json ────────────────────────────────
builder.Configuration.AddOcelot();
// Ocelot 會在 Configuration 中尋找 "Routes" 與 "SwaggerEndPoints" 區段

// ── 步驟 2：註冊服務 ───────────────────────────────────────
builder.Services.AddControllers();    // Swashbuckle 需要
builder.Services.AddOcelot();         // 註冊 Ocelot 服務
builder.Services.AddSwaggerGen();     // 必須在 AddSwaggerForOcelot 之前
builder.Services.AddSwaggerForOcelot(builder.Configuration);

var app = builder.Build();

// ── 步驟 3：Swagger UI（聚合下游文件）───────────────────────
app.UseSwaggerForOcelotUI(opt =>
{
    opt.PathToSwaggerGenerator = "/swagger/docs";
});

// ── 步驟 4：啟動 Ocelot（必須是最後一個中介軟體）───────────
await app.UseOcelot();
app.Run();
```

### 各方法用途

| 方法 | 說明 |
|------|------|
| `AddOcelot()` (Configuration) | 從 `ocelot.json` 載入路由設定到 Configuration |
| `AddOcelot()` (Services) | 註冊 Ocelot 路由比對、轉發等核心服務 |
| `AddSwaggerForOcelot()` | 註冊 MMLib，讓 Gateway 能抓取並聚合下游 swagger.json |
| `UseSwaggerForOcelotUI()` | 提供 Swagger UI 頁面 + `/swagger/docs/{version}/{key}` 端點 |
| `UseOcelot()` | 啟動 Ocelot 中介軟體，必須放在管線最後（它會攔截所有請求） |

> **注意**：`UseOcelot()` 會攔截所有未被前面中介軟體處理的請求，
> 所以 Swagger UI 的靜態檔必須在它之前掛載，否則 Swagger 頁面會被 Ocelot 當成路由請求處理。

---

## 6. ocelot.json 完整結構

`ocelot.json` 是 Ocelot 的核心設定檔，由三大區塊組成：

```json
{
  "Routes": [ ... ],           // 路由規則陣列
  "SwaggerEndPoints": [ ... ], // Swagger 文件來源（MMLib 專屬）
  "GlobalConfiguration": { }   // 全域設定
}
```

---

## 7. Route 路由設定詳解

每一條 Route 定義了「一組 Upstream ↔ Downstream 的對應關係」。

### 7.1 基本結構

```json
{
  "UpstreamPathTemplate":   "/api/orders/{everything}",
  "UpstreamHttpMethod":     [ "GET", "POST", "PUT", "DELETE" ],
  "DownstreamPathTemplate": "/api/orders/{everything}",
  "DownstreamScheme":       "http",
  "DownstreamHostAndPorts": [
    { "Host": "localhost", "Port": 5201 }
  ],
  "SwaggerKey": "orders"
}
```

### 7.2 各欄位說明

| 欄位 | 必填 | 說明 |
|------|:----:|------|
| `UpstreamPathTemplate` | ✅ | Client 打過來的路徑模板。`{everything}` 是萬用字元，比對剩餘所有路徑 |
| `UpstreamHttpMethod` | ✅ | 允許的 HTTP 方法陣列 |
| `DownstreamPathTemplate` | ✅ | 轉發到下游服務的路徑模板，可使用相同或不同的變數 |
| `DownstreamScheme` | ✅ | 下游服務的協定：`http` 或 `https` |
| `DownstreamHostAndPorts` | ✅ | 下游服務的主機和埠號，可設多個做負載平衡 |
| `SwaggerKey` | ❌ | 與 `SwaggerEndPoints` 配對的識別鍵，用來讓 MMLib 知道這條 Route 屬於哪個 Swagger 文件 |

### 7.3 路徑模板變數

| 變數 | 說明 | 範例 |
|------|------|------|
| `{everything}` | 萬用字元，比對剩餘所有路徑片段 | `/api/orders/{everything}` 會比對 `/api/orders/1`、`/api/orders/filter?status=x` |
| `{id}` | 具名變數，可在 Downstream 中使用相同變數名 | 上下游可以用不同路徑組合 |

### 7.4 路徑轉換範例

```
Upstream:   GET http://localhost:5000/api/orders/1
                 ↓ 比對 "/api/orders/{everything}"，everything = "1"
Downstream: GET http://localhost:5201/api/orders/1
                 ↓ 替換 "/api/orders/{everything}"，everything = "1"
```

上下游路徑可以不一樣（路徑重寫）：

```json
{
  "UpstreamPathTemplate":   "/gateway/order-api/{everything}",
  "DownstreamPathTemplate": "/api/orders/{everything}"
}
```

這樣 Client 打 `/gateway/order-api/1`，實際轉發到 `/api/orders/1`。

### 7.5 本專案的 Route 設定

| Route | Upstream 路徑 | 下游服務 | Port | SwaggerKey |
|-------|--------------|---------|------|------------|
| 版本化 API v1 | `/api/v1/{everything}` | ApiVersioningDemo | 5200 | `v1` |
| 版本化 API v2 | `/api/v2/{everything}` | ApiVersioningDemo | 5200 | `v2` |
| Products | `/api/products/{everything}` | ApiVersioningDemo | 5200 | _(無)_ |
| Orders | `/api/orders/{everything}` | OrderService | 5201 | `orders` |
| Users | `/api/users/{everything}` | UserService | 5202 | `users` |

> **注意**：Products 這條 Route 沒有 `SwaggerKey`，所以它不會在 Swagger UI 的下拉選單出現。  
> 這代表同一個下游服務可以有多條 Route，只有有 `SwaggerKey` 的才會在 Swagger 顯示。

---

## 8. SwaggerEndPoints 設定詳解

`SwaggerEndPoints` 是 **MMLib.SwaggerForOcelot** 專屬的設定，告訴 Gateway 去哪裡抓取下游服務的 `swagger.json`。

### 8.1 基本結構

```json
{
  "Key": "orders",
  "TransformByOcelotConfig": false,
  "Config": [
    {
      "Name": "Order Service",
      "Version": "v1",
      "Url": "http://localhost:5201/swagger/v1/swagger.json"
    }
  ]
}
```

### 8.2 各欄位說明

| 欄位 | 必填 | 說明 |
|------|:----:|------|
| `Key` | ✅ | 與 Route 的 `SwaggerKey` 配對。MMLib 靠這個值將 Route 與 Swagger 來源關聯 |
| `TransformByOcelotConfig` | ❌ | 是否自動將下游 swagger.json 的路徑轉換成 Gateway 的路徑。**預設 `true`** |
| `Config` | ✅ | Swagger 文件來源陣列，一個 Key 可以有多個版本 |
| `Config[].Name` | ✅ | 顯示在 Swagger UI 下拉選單的名稱 |
| `Config[].Version` | ✅ | 文件版本號，決定了 Gateway 端點的 URL：`/swagger/docs/{Version}/{Key}` |
| `Config[].Url` | ✅ | 下游服務 swagger.json 的完整 URL |

### 8.3 Key 與 SwaggerKey 的配對關係

```
Route (ocelot.json)                    SwaggerEndPoints (ocelot.json)
┌─────────────────────┐              ┌───────────────────────────────┐
│ UpstreamPathTemplate│              │ Key: "orders"                 │
│ /api/orders/{all}   │◄── 配對 ──►  │ Config:                       │
│ SwaggerKey: "orders"│              │   Name: "Order Service"       │
└─────────────────────┘              │   Version: "v1"               │
                                     │   Url: http://..swagger.json  │
                                     └───────────────────────────────┘
```

MMLib 會用 `Key` 找出對應的 Route，並在 Swagger UI 生成以下 URL：

```
/swagger/docs/{Version}/{Key}
→ /swagger/docs/v1/orders
```

### 8.4 TransformByOcelotConfig 詳解

| 值 | 行為 |
|----|------|
| `true` (預設) | MMLib 會嘗試將下游 swagger.json 內的路徑（如 `/api/orders/`）依 Route 的 Upstream/Downstream 規則做路徑轉換 |
| `false` | MMLib 直接透傳下游的 swagger.json，不做任何路徑轉換 |

> **踩坑**：當 Route 使用 `{everything}` 萬用字元時，`TransformByOcelotConfig: true` 的路徑轉換邏輯
> 會因為「無法精確比對子路徑」而失敗（丟出 `NullReferenceException`），導致整個 Swagger 端點靜默消失。
> **建議統一設為 `false`**，除非上下游路徑不同且需要自動轉換。

### 8.5 一個 Key 多個版本

同一個下游服務提供多版本的 swagger.json 時：

```json
{
  "Key": "v1",
  "TransformByOcelotConfig": false,
  "Config": [
    {
      "Name": "Product API V1",
      "Version": "v1",
      "Url": "http://localhost:5200/swagger/v1/swagger.json"
    }
  ]
},
{
  "Key": "v2",
  "TransformByOcelotConfig": false,
  "Config": [
    {
      "Name": "Product API V2",
      "Version": "v2",
      "Url": "http://localhost:5200/swagger/v2/swagger.json"
    }
  ]
}
```

兩個 SwaggerEndPoints 雖然指向同一個下游服務 (port 5200)，但使用不同的 `Key`，
在 Swagger UI 會出現為兩個獨立的選項。

### 8.6 本專案的 SwaggerEndPoints 對照

| Key | Name | Version | 下游 Url | Gateway 端點 |
|-----|------|---------|---------|-------------|
| `v1` | Product API V1 | v1 | `http://localhost:5200/swagger/v1/swagger.json` | `/swagger/docs/v1/v1` |
| `v2` | Product API V2 | v2 | `http://localhost:5200/swagger/v2/swagger.json` | `/swagger/docs/v2/v2` |
| `orders` | Order Service | v1 | `http://localhost:5201/swagger/v1/swagger.json` | `/swagger/docs/v1/orders` |
| `users` | User Service | v1 | `http://localhost:5202/swagger/v1/swagger.json` | `/swagger/docs/v1/users` |

---

## 9. GlobalConfiguration 全域設定

```json
{
  "GlobalConfiguration": {
    "BaseUrl": "http://localhost:5000"
  }
}
```

| 欄位 | 說明 |
|------|------|
| `BaseUrl` | Gateway 自己對外暴露的根 URL，某些功能（如 Service Discovery、Request Aggregation）會用到 |

其他常見的全域設定（本專案未使用）：

| 欄位 | 說明 |
|------|------|
| `ServiceDiscoveryProvider` | 設定 Consul / Eureka 等服務發現提供者 |
| `RateLimitOptions` | 全域速率限制設定 |
| `QoSOptions` | 服務品質設定（逾時、熔斷等） |

---

## 10. 請求處理流程

以 `GET http://localhost:5000/api/orders/1` 為例：

```
Step 1: Client → Gateway
        GET http://localhost:5000/api/orders/1

Step 2: Ocelot 路由表比對
        ┌─ /api/v1/{everything}      → 不符合
        ├─ /api/v2/{everything}      → 不符合
        ├─ /api/products/{everything} → 不符合
        ├─ /api/orders/{everything}  → ✅ 命中！everything = "1"
        └─ /api/users/{everything}   → 跳過

Step 3: 解析 Downstream 設定
        Scheme: http
        Host:   localhost
        Port:   5201
        Path:   /api/orders/1  (把 {everything} 替換為 "1")

Step 4: Gateway → OrderService
        GET http://localhost:5201/api/orders/1

Step 5: OrderService 處理請求，回傳 JSON
        { "id": 1, "product": "筆記型電腦", ... }

Step 6: Gateway → Client
        200 OK
        { "id": 1, "product": "筆記型電腦", ... }
```

---

## 11. 本專案完整範例對照

### 下游服務一覽

| 服務 | Port | 路由格式 | Swagger 位址 |
|------|------|---------|-------------|
| ApiVersioningDemo | 5200 | `/api/v{version}/data` | `/swagger/v1/swagger.json`、`/swagger/v2/swagger.json` |
| OrderService | 5201 | `/api/orders` | `/swagger/v1/swagger.json` |
| UserService | 5202 | `/api/users` | `/swagger/v1/swagger.json` |

### 下游服務的 Swagger 設定方式

每個下游服務自己需要有 Swashbuckle 設定，才能產生 `swagger.json`：

```csharp
// OrderService/Program.cs
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new() { Title = "Order Service", Version = "v1" });
});

app.UseSwagger();   // 產生 /swagger/v1/swagger.json
app.UseSwaggerUI(); // 自己的 Swagger UI（選用）
```

### Gateway 完整的 ocelot.json

```json
{
  "Routes": [
    {
      "UpstreamPathTemplate": "/api/v1/{everything}",
      "UpstreamHttpMethod": [ "GET", "POST", "PUT", "DELETE", "PATCH" ],
      "DownstreamPathTemplate": "/api/v1/{everything}",
      "DownstreamScheme": "http",
      "DownstreamHostAndPorts": [
        { "Host": "localhost", "Port": 5200 }
      ],
      "SwaggerKey": "v1"
    },
    {
      "UpstreamPathTemplate": "/api/v2/{everything}",
      "UpstreamHttpMethod": [ "GET", "POST", "PUT", "DELETE", "PATCH" ],
      "DownstreamPathTemplate": "/api/v2/{everything}",
      "DownstreamScheme": "http",
      "DownstreamHostAndPorts": [
        { "Host": "localhost", "Port": 5200 }
      ],
      "SwaggerKey": "v2"
    },
    {
      "UpstreamPathTemplate": "/api/orders/{everything}",
      "UpstreamHttpMethod": [ "GET", "POST", "PUT", "DELETE" ],
      "DownstreamPathTemplate": "/api/orders/{everything}",
      "DownstreamScheme": "http",
      "DownstreamHostAndPorts": [
        { "Host": "localhost", "Port": 5201 }
      ],
      "SwaggerKey": "orders"
    },
    {
      "UpstreamPathTemplate": "/api/users/{everything}",
      "UpstreamHttpMethod": [ "GET", "POST", "PUT", "DELETE" ],
      "DownstreamPathTemplate": "/api/users/{everything}",
      "DownstreamScheme": "http",
      "DownstreamHostAndPorts": [
        { "Host": "localhost", "Port": 5202 }
      ],
      "SwaggerKey": "users"
    }
  ],
  "SwaggerEndPoints": [
    {
      "Key": "v1",
      "TransformByOcelotConfig": false,
      "Config": [
        {
          "Name": "Product API V1",
          "Version": "v1",
          "Url": "http://localhost:5200/swagger/v1/swagger.json"
        }
      ]
    },
    {
      "Key": "v2",
      "TransformByOcelotConfig": false,
      "Config": [
        {
          "Name": "Product API V2",
          "Version": "v2",
          "Url": "http://localhost:5200/swagger/v2/swagger.json"
        }
      ]
    },
    {
      "Key": "orders",
      "TransformByOcelotConfig": false,
      "Config": [
        {
          "Name": "Order Service",
          "Version": "v1",
          "Url": "http://localhost:5201/swagger/v1/swagger.json"
        }
      ]
    },
    {
      "Key": "users",
      "TransformByOcelotConfig": false,
      "Config": [
        {
          "Name": "User Service",
          "Version": "v1",
          "Url": "http://localhost:5202/swagger/v1/swagger.json"
        }
      ]
    }
  ],
  "GlobalConfiguration": {
    "BaseUrl": "http://localhost:5000"
  }
}
```

### 新增一個微服務的步驟 (Checklist)

假設要新增一個 `PaymentService` 在 port 5203：

1. **下游服務**：確保 `PaymentService` 有 `UseSwagger()` 產生 `/swagger/v1/swagger.json`
2. **ocelot.json — 加 Route**：
   ```json
   {
     "UpstreamPathTemplate": "/api/payments/{everything}",
     "UpstreamHttpMethod": [ "GET", "POST", "PUT", "DELETE" ],
     "DownstreamPathTemplate": "/api/payments/{everything}",
     "DownstreamScheme": "http",
     "DownstreamHostAndPorts": [
       { "Host": "localhost", "Port": 5203 }
     ],
     "SwaggerKey": "payments"
   }
   ```
3. **ocelot.json — 加 SwaggerEndPoint**：
   ```json
   {
     "Key": "payments",
     "TransformByOcelotConfig": false,
     "Config": [
       {
         "Name": "Payment Service",
         "Version": "v1",
         "Url": "http://localhost:5203/swagger/v1/swagger.json"
       }
     ]
   }
   ```
4. **重啟 Gateway** 讓新設定生效

---

## 12. 常見問題與踩坑紀錄

### 12.1 Swagger UI 看不到新加的微服務

**症狀**：`/swagger/docs/v1/orders` 回傳 200，但 Swagger UI 下拉只有舊的兩個。

**原因**：瀏覽器快取了舊的 `index.js`（內含 Swagger UI 的 urls 清單）。

**解法**：
- `Ctrl + Shift + R` 硬重新整理
- 開無痕模式
- 在 Gateway 加上 `Cache-Control: no-store, no-cache` 標頭（本專案已在 Program.cs 加上）

### 12.2 TransformByOcelotConfig 導致 NullReferenceException

**症狀**：Gateway 的 `/swagger/docs/{version}/{key}` 回傳 500 錯誤：  
`NullReferenceException at SwaggerServiceDiscoveryProvider.GetSwaggerUriAsync`

**原因**：`TransformByOcelotConfig` 預設為 `true`，MMLib 嘗試做路徑轉換時，  
找不到精確比對的 Route（因為用了 `{everything}` 萬用字元），導致空引用。

**解法**：在 SwaggerEndPoint 明確設定 `"TransformByOcelotConfig": false`。

### 12.3 MMLib 的 /swagger/docs 回應缺少 Content-Type

**症狀**：Swagger UI 顯示 "Failed to load API definition"。

**原因**：MMLib 10.0.0 的 `/swagger/docs/{version}/{key}` 端點沒有設定 `Content-Type`，  
瀏覽器無法解析回應。

**解法**：在 Program.cs 用中介軟體手動補上 Content-Type：

```csharp
app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/swagger/docs"))
    {
        context.Response.OnStarting(() =>
        {
            context.Response.ContentType = "application/json; charset=utf-8";
            return Task.CompletedTask;
        });
    }
    await next();
});
```

### 12.4 UseOcelot 攔截了 Swagger 請求

**症狀**：Swagger UI 出現 404 或路由錯誤。

**原因**：`UseOcelot()` 必須放在中介軟體管線的**最後面**，  
否則它會攔截所有請求（包括 Swagger 靜態檔）。

**解法**：確保 `UseSwaggerForOcelotUI()` 在 `UseOcelot()` 之前。

### 12.5 一次啟動所有服務

使用 `start-all.ps1`：

```powershell
# 建置 + 啟動 + 常駐（不自動關閉）
.\start-all.ps1 -NoWait

# 先停掉舊程序再啟動
.\start-all.ps1 -StopExisting -NoWait
```
