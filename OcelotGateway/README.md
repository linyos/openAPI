# OcelotGateway — 使用 Ocelot 實作 API 版本路由

這個專案示範如何以 **Ocelot API Gateway** 作為統一入口，  
對外暴露版本化的 API，內部轉發到下游服務，  
並透過 **MMLib.SwaggerForOcelot** 在 Gateway 的 Swagger UI 中聚合所有版本的文件。

> **下游服務**：使用 [ApiVersioningManual](../ApiVersioningManual/README.md) 專案（port 5200）

---

## 目錄

1. [整體架構](#整體架構)
2. [套件需求](#套件需求)
3. [專案結構](#專案結構)
4. [ocelot.json 設定說明](#ocelotjson-設定說明)
5. [Program.cs 設定說明](#programcs-設定說明)
6. [MMLib.SwaggerForOcelot 運作原理](#mmlibswaggerforocelot-運作原理)
7. [啟動與測試](#啟動與測試)
8. [完整流程圖](#完整流程圖)
9. [與其他做法的比較](#與其他做法的比較)

---

## 整體架構

```
              ┌─────────────────────────────────────┐
Client        │         OcelotGateway               │
              │         port 5000                   │
GET /api/v1/──▶  ocelot.json 路由表                 │──▶ ApiVersioningManual
GET /api/v2/──▶  比對 UpstreamPathTemplate          │    port 5200
              │                                     │
GET /swagger ─▶  MMLib.SwaggerForOcelot             │──▶ 抓取下游 swagger.json
              │  聚合 V1 / V2 文件                  │    並在 Gateway UI 呈現
              └─────────────────────────────────────┘
```

**沒有用到任何 `Asp.Versioning` 套件**，版本控制完全靠：
- 下游服務：`[Route("api/v1/[controller]")]` 路由寫死
- Gateway：ocelot.json 的 `UpstreamPathTemplate` 比對版本號

---

## 套件需求

```bash
# Gateway 專案
dotnet add package Ocelot
dotnet add package MMLib.SwaggerForOcelot

# 下游服務（ApiVersioningManual）
dotnet add package Swashbuckle.AspNetCore
```

| 套件 | 用途 |
|------|------|
| `Ocelot` | API Gateway 核心：路由、負載平衡、Rate Limiting |
| `MMLib.SwaggerForOcelot` | 從各下游服務抓取 swagger.json，統一在 Gateway 的 Swagger UI 呈現 |
| `Swashbuckle.AspNetCore` | 下游服務產生 OpenAPI 文件（Gateway 本身不需要這個）|

---

## 專案結構

```
OcelotGateway/
├── ocelot.json        ← 路由規則、下游位址、Swagger 來源設定
└── Program.cs         ← 只有 5 行核心設定
```

---

## ocelot.json 設定說明

```json
{
  "Routes": [
    {
      "UpstreamPathTemplate":   "/api/v1/{everything}",   // Gateway 對外暴露的路徑
      "UpstreamHttpMethod":     ["GET", "POST", "PUT", "DELETE", "PATCH"],
      "DownstreamPathTemplate": "/api/v1/{everything}",   // 轉發到下游的路徑
      "DownstreamScheme":       "http",
      "DownstreamHostAndPorts": [{ "Host": "localhost", "Port": 5200 }],
      "SwaggerKey":             "v1"                      // 連結到 SwaggerEndPoints
    },
    {
      "UpstreamPathTemplate":   "/api/v2/{everything}",
      "UpstreamHttpMethod":     ["GET", "POST", "PUT", "DELETE", "PATCH"],
      "DownstreamPathTemplate": "/api/v2/{everything}",
      "DownstreamScheme":       "http",
      "DownstreamHostAndPorts": [{ "Host": "localhost", "Port": 5200 }],
      "SwaggerKey":             "v2"
    }
  ],
  "SwaggerEndPoints": [
    {
      "Key": "v1",
      "TransformByOcelotConfig": false,
      "Config": [{
        "Name":    "Product API V1",
        "Version": "v1",
        "Url":     "http://localhost:5200/swagger/v1/swagger.json"  // 從下游取得
      }]
    },
    {
      "Key": "v2",
      "TransformByOcelotConfig": false,
      "Config": [{
        "Name":    "Product API V2",
        "Version": "v2",
        "Url":     "http://localhost:5200/swagger/v2/swagger.json"
      }]
    }
  ],
  "GlobalConfiguration": {
    "BaseUrl": "http://localhost:5000"
  }
}
```

### 重要欄位說明

| 欄位 | 說明 |
|------|------|
| `UpstreamPathTemplate` | Client 呼叫 Gateway 的 URL 樣板，`{everything}` 為萬用符 |
| `DownstreamPathTemplate` | 轉發到下游的 URL 樣板（可以與 Upstream 不同做路徑改寫）|
| `DownstreamHostAndPorts` | 下游服務的 Host 與 Port，支援多個（負載平衡）|
| `SwaggerKey` | 對應 `SwaggerEndPoints` 中的 `Key`，告訴 MMLib 這條路由屬於哪份文件 |
| `TransformByOcelotConfig` | `true` = MMLib 依路由設定改寫 swagger.json 路徑；`false` = 直接使用下游原始路徑 |

---

## Program.cs 設定說明

```csharp
builder.Configuration.AddOcelot();           // 1. 載入 ocelot.json

builder.Services.AddControllers();           // 2. Swashbuckle 需要 MVC 服務
builder.Services.AddOcelot();                // 3. 註冊 Ocelot
builder.Services.AddSwaggerGen();            // 4. 必須在 AddSwaggerForOcelot 之前
builder.Services.AddSwaggerForOcelot(builder.Configuration);  // 5. 聚合設定

// 6. 修正 MMLib 的 Content-Type 缺失問題（⚠️ 必須加，否則 Swagger UI 空白）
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

app.UseSwaggerForOcelotUI(opt =>
{
    opt.PathToSwaggerGenerator = "/swagger/docs";  // MMLib 產生文件的路徑前綴
});

await app.UseOcelot();  // Ocelot 必須是最後一個中介軟體
```

> **⚠️ MMLib Content-Type Bug**：MMLib 的 `/swagger/docs/*` 回傳 JSON 時缺少
> `Content-Type: application/json`，導致 Swagger UI 無法解析（畫面空白）。
> 用 `Response.OnStarting()` hook 在 headers 送出前補上即可解決。

> `AddControllers()` 雖然 Gateway 沒有自己的 Controller，  
> 但 Swashbuckle 內部需要 `IApiDescriptionGroupCollectionProvider`，  
> 這個服務由 MVC 服務提供。

---

## MMLib.SwaggerForOcelot 運作原理

```
1. Gateway 啟動時
   MMLib 讀取 ocelot.json 中的 SwaggerEndPoints 設定

2. Client 開啟 /swagger
   Swagger UI 向 Gateway 請求文件清單

3. Swagger UI 請求 /swagger/docs/v1/v1/swagger.json
   MMLib 去下游 http://localhost:5200/swagger/v1/swagger.json 取得原始文件
   （TransformByOcelotConfig: false → 直接回傳，不改寫路徑）

4. Swagger UI 顯示文件
   使用者可在下拉選單切換 V1 / V2
```

MMLib 產生的文件路徑格式：
```
/swagger/docs/{SwaggerKey}/{Version}/swagger.json
   ↓             ↓            ↓
/swagger/docs/  v1    /      v1    /swagger.json
/swagger/docs/  v2    /      v2    /swagger.json
```

---

## 啟動與測試

需要同時啟動兩個服務：

```bash
# 終端機 1：啟動下游服務
cd ApiVersioningManual
dotnet run --urls "http://localhost:5200"

# 終端機 2：啟動 Gateway
cd OcelotGateway
dotnet run --urls "http://localhost:5000"
```

開啟 Swagger UI：
```
http://localhost:5000/swagger
```

curl 測試（透過 Gateway 呼叫，下游完全透明）：
```bash
# V1 — 只有 id, name
curl http://localhost:5000/api/v1/data/GetData

# V2 — 有 id, name, price, stock
curl http://localhost:5000/api/v2/data/GetData

# V2 搜尋
curl "http://localhost:5000/api/v2/data/SearchData?keyword=鍵盤"
```

---

## 完整流程圖

```
Client
  │
  │  GET http://localhost:5000/api/v2/data/GetData
  ▼
OcelotGateway (port 5000)
  │
  │  ocelot.json 比對：
  │  UpstreamPathTemplate = "/api/v2/{everything}"  ✅ 符合
  │
  │  轉發到：
  │  http://localhost:5200/api/v2/data/GetData
  ▼
ApiVersioningManual (port 5200)
  │
  │  [Route("api/v2/[controller]")] DataController
  │  [HttpGet("GetData")]
  ▼
  回傳 ProductV2[] { id, name, price, stock }
  │
  ◀──────────────────────────────────────────────
OcelotGateway 將回應原封不動轉回 Client
```

---

## 與其他做法的比較

| 比較項目 | 無套件直連 | 有套件直連 | Ocelot Gateway（本專案）|
|----------|:---:|:---:|:---:|
| 下游服務需要版本套件 | ❌ | ✅ | ❌ |
| Client 直接連下游 | ✅ | ✅ | ❌（只連 Gateway）|
| 可隱藏下游實際位址 | ❌ | ❌ | ✅ |
| 路由邏輯集中管理 | ❌ | ❌ | ✅ ocelot.json |
| 可做負載平衡 | ❌ | ❌ | ✅ DownstreamHostAndPorts |
| 可做 Rate Limiting | ❌ | ❌ | ✅ Ocelot 內建 |
| Swagger 聚合多個下游 | ❌ | ❌ | ✅ MMLib |
| 需同時啟動多個服務 | ❌ | ❌ | ✅ |
| 適合場景 | 單體 / 小專案 | 單體 / 小專案 | 微服務 / 多服務 |
