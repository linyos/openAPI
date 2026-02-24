# API Versioning Demo — OpenAPI / Swagger 版本控制指南

這個專案示範如何在 ASP.NET Core 中，以 **URL 路徑版本** 的方式管理多版本 API，
並透過 **Swagger / OpenAPI** 為每個版本自動產生獨立文件。

---

## 目錄

- [API Versioning Demo — OpenAPI / Swagger 版本控制指南](#api-versioning-demo--openapi--swagger-版本控制指南)
  - [目錄](#目錄)
  - [什麼是 OpenAPI / Swagger？](#什麼是-openapi--swagger)
  - [什麼是 API Versioning？](#什麼是-api-versioning)
  - [版本控制策略比較](#版本控制策略比較)
  - [專案結構](#專案結構)
  - [安裝套件](#安裝套件)
  - [核心設定說明](#核心設定說明)
  - [Controller 版本標記](#controller-版本標記)
  - [Swagger 多版本文件設定](#swagger-多版本文件設定)
  - [回應模型差異](#回應模型差異)
  - [API 端點總覽](#api-端點總覽)
  - [啟動與測試](#啟動與測試)
  - [運作流程圖](#運作流程圖)

---

## 什麼是 OpenAPI / Swagger？

| 名詞 | 說明 |
|------|------|
| **OpenAPI** | 描述 RESTful API 的**規格標準**（JSON / YAML 格式），前身為 Swagger Specification，目前由 Linux Foundation 維護。定義了端點路徑、請求/回應結構、驗證方式等資訊。 |
| **Swagger** | 實作 OpenAPI 規格的**工具集**，包含 Swagger UI（互動式文件網頁）、Swagger Editor、Swagger Codegen 等。在 .NET 中最常用的實作是 **Swashbuckle**。 |

```
你的程式碼
    ↓  Swashbuckle 掃描
OpenAPI JSON 規格文件（/swagger/v1/swagger.json）
    ↓  Swagger UI 讀取
互動式 API 文件網頁（/swagger）
```

---

## 什麼是 API Versioning？

當 API 需要新增欄位、修改行為或引入**不相容的變更**時，若直接修改現有端點，
會導致已部署的舊版用戶端（App、第三方服務）發生錯誤。

**版本控制**讓新舊版本並存：

- 舊用戶端繼續呼叫 `v1` → 不受影響
- 新用戶端使用 `v2` → 取得增強功能

---

## 版本控制策略比較

| 策略 | 範例 | 優點 | 缺點 |
|------|------|------|------|
| **URL 路徑**（本專案採用）| `/api/v1/data` | 直觀、易測試、可直接貼上 URL | URL 較長 |
| Query String | `/api/data?version=1` | 不改變路徑結構 | 容易被忽略或遺漏 |
| HTTP Header | `api-version: 1` | URL 保持乾淨 | 不易手動測試 |
| Media Type | `Accept: application/json;v=1` | 符合 REST 純粹主義 | 設定最複雜 |

---

## 專案結構

```
ApiVersioningDemo/
├── Program.cs                         ← 服務註冊 & 中介軟體管線
├── Swagger/
│   └── ConfigureSwaggerOptions.cs    ← 為每個版本自動產生 OpenAPI 文件
└── Controllers/
    ├── V1/
    │   └── DataController.cs         ← v1 端點：/api/v1/data/...
    └── V2/
        └── DataController.cs         ← v2 端點：/api/v2/data/...
```

---

## 安裝套件

```bash
dotnet add package Asp.Versioning.Mvc
dotnet add package Asp.Versioning.Mvc.ApiExplorer
dotnet add package Swashbuckle.AspNetCore
```

| 套件 | 用途 |
|------|------|
| `Asp.Versioning.Mvc` | 提供 `[ApiVersion]` 屬性與版本路由約束 |
| `Asp.Versioning.Mvc.ApiExplorer` | 將版本資訊整合進 ApiExplorer，讓 Swagger 能讀取 |
| `Swashbuckle.AspNetCore` | 產生 OpenAPI JSON 並渲染 Swagger UI |

---

## 核心設定說明

**`Program.cs`**

```csharp
// 步驟 1：啟用 Controller
builder.Services.AddControllers();

// 步驟 2：設定 API 版本控制
builder.Services.AddApiVersioning(options =>
{
    options.DefaultApiVersion = new ApiVersion(1, 0); // 預設版本 v1
    options.AssumeDefaultVersionWhenUnspecified = true; // 未指定版本時自動套用預設
    options.ReportApiVersions = true;                   // Response Header 回報版本
})
.AddApiExplorer(options =>
{
    options.GroupNameFormat = "'v'VVV";        // 格式化為 "v1"、"v2"
    options.SubstituteApiVersionInUrl = true;  // 替換路由中的 {version} 佔位符
});

// 步驟 3：注入 Swagger 多版本設定
builder.Services.AddTransient<IConfigureOptions<SwaggerGenOptions>, ConfigureSwaggerOptions>();
builder.Services.AddSwaggerGen();

// 步驟 4：中介軟體 — 為每個版本建立 Swagger UI 入口
app.UseSwagger();
app.UseSwaggerUI(uiOptions =>
{
    foreach (var description in apiVersionDescriptions.ApiVersionDescriptions)
    {
        uiOptions.SwaggerEndpoint(
            $"/swagger/{description.GroupName}/swagger.json",
            $"Demo API {description.GroupName.ToUpperInvariant()}");
    }
});
```

> `ReportApiVersions = true` 讓每次回應的 Header 都包含  
> `api-supported-versions: 1.0, 2.0`，方便用戶端感知可用版本。

---

## Controller 版本標記

版本控制的關鍵在於兩個 Attribute：

```csharp
[ApiVersion("1.0")]                                    // ← 宣告屬於哪個版本
[Route("api/v{version:apiVersion}/[controller]")]      // ← 路由樣板含版本佔位符
public class DataController : ControllerBase { }
```

- `[ApiVersion("1.0")]`：告訴框架這個 Controller 只回應 v1 的請求
- `v{version:apiVersion}`：路由約束，確保 URL 中的版本號與 `[ApiVersion]` 相符

**V1 Controller**（`Controllers/V1/DataController.cs`）

```csharp
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
public class DataController : ControllerBase
{
    [HttpGet("GetData")]         // → GET /api/v1/data/GetData
    [HttpGet("GetData/{id}")]    // → GET /api/v1/data/GetData/1
}
```

**V2 Controller**（`Controllers/V2/DataController.cs`）

```csharp
[ApiVersion("2.0")]
[Route("api/v{version:apiVersion}/[controller]")]
public class DataController : ControllerBase
{
    [HttpGet("GetData")]         // → GET /api/v2/data/GetData
    [HttpGet("GetData/{id}")]    // → GET /api/v2/data/GetData/1
    [HttpGet("SearchData")]      // → GET /api/v2/data/SearchData?keyword=鍵盤  (V2 新增)
}
```

---

## Swagger 多版本文件設定

**`Swagger/ConfigureSwaggerOptions.cs`**

這個類別實作 `IConfigureOptions<SwaggerGenOptions>`，在 DI 容器初始化後才執行，
確保能取得所有已註冊的 API 版本清單：

```csharp
public class ConfigureSwaggerOptions(IApiVersionDescriptionProvider provider)
    : IConfigureOptions<SwaggerGenOptions>
{
    public void Configure(SwaggerGenOptions options)
    {
        // 迴圈讓每個版本都有一份獨立的 swagger.json
        foreach (var description in provider.ApiVersionDescriptions)
        {
            options.SwaggerDoc(description.GroupName, new OpenApiInfo
            {
                Title = "API Versioning Demo",
                Version = description.ApiVersion.ToString(),
                Description = "..."
            });
        }
    }
}
```

每個版本各自對應一份 JSON 規格文件：

| 版本 | OpenAPI JSON 路徑 |
|------|-------------------|
| v1 | `/swagger/v1/swagger.json` |
| v2 | `/swagger/v2/swagger.json` |

---

## 回應模型差異

**V1 — `ProductV1`**（基本資訊）

```json
{
  "id": 1,
  "name": "筆記型電腦"
}
```

**V2 — `ProductV2`**（增強資訊，新增 `price` 與 `stock`）

```json
{
  "id": 1,
  "name": "筆記型電腦",
  "price": 35000,
  "stock": 10
}
```

| 欄位 | V1 | V2 |
|------|:---:|:---:|
| `id` | ✅ | ✅ |
| `name` | ✅ | ✅ |
| `price` | ❌ | ✅ |
| `stock` | ❌ | ✅ |

---

## API 端點總覽

| 版本 | 方法 | 路徑 | 說明 |
|------|------|------|------|
| V1 | GET | `/api/v1/data/GetData` | 取得所有產品（id, name）|
| V1 | GET | `/api/v1/data/GetData/{id}` | 依 id 取得單筆產品（V1）|
| V2 | GET | `/api/v2/data/GetData` | 取得所有產品（id, name, price, stock）|
| V2 | GET | `/api/v2/data/GetData/{id}` | 依 id 取得單筆產品（V2）|
| V2 | GET | `/api/v2/data/SearchData?keyword=` | 關鍵字搜尋產品（V2 新增）|

---

## 啟動與測試

```bash
# 啟動
dotnet run --urls "http://localhost:5100"

# 開啟 Swagger UI（可切換 V1 / V2 下拉選單）
http://localhost:5100/swagger

# 直接呼叫測試
curl http://localhost:5100/api/v1/data/GetData
curl http://localhost:5100/api/v2/data/GetData
curl "http://localhost:5100/api/v2/data/SearchData?keyword=鍵盤"
```

---

## 運作流程圖

```
HTTP Request
    │
    ▼
路由中介軟體解析 URL
    │
    ├─ /api/v1/... ─→ [ApiVersion("1.0")] DataController (V1)
    │                       └─ ProductV1 { id, name }
    │
    └─ /api/v2/... ─→ [ApiVersion("2.0")] DataController (V2)
                            └─ ProductV2 { id, name, price, stock }


Swagger UI (/swagger)
    │
    ├─ 下拉選單 "Demo API V1" ─→ 讀取 /swagger/v1/swagger.json
    │                               └─ 僅顯示 v1 的端點與 ProductV1 模型
    │
    └─ 下拉選單 "Demo API V2" ─→ 讀取 /swagger/v2/swagger.json
                                    └─ 顯示 v2 的端點（含 SearchData）與 ProductV2 模型
```
