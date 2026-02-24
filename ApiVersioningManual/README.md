# API Versioning Manual — 不使用套件的版本控制

這個專案示範在 **不安裝 `Asp.Versioning` 套件**的情況下，  
僅靠 ASP.NET Core 內建路由機制 + **Swashbuckle**，實現多版本 API 與 Swagger UI 切換。

> 對照組：[ApiVersioningDemo](../ApiVersioningDemo/README.md)（使用 `Asp.Versioning` 套件版本）

---

## 目錄

- [API Versioning Manual — 不使用套件的版本控制](#api-versioning-manual--不使用套件的版本控制)
  - [目錄](#目錄)
  - [核心原理](#核心原理)
  - [套件需求](#套件需求)
  - [專案結構](#專案結構)
  - [Controller 路由設定](#controller-路由設定)
  - [Swagger 多版本設定](#swagger-多版本設定)
    - [`DocInclusionPredicate` — 關鍵所在](#docinclusionpredicate--關鍵所在)
  - [Program.cs 完整設定](#programcs-完整設定)
  - [回應模型差異](#回應模型差異)
  - [API 端點總覽](#api-端點總覽)
  - [啟動與測試](#啟動與測試)
  - [與套件版本的差異比較](#與套件版本的差異比較)
    - [選擇建議](#選擇建議)

---

## 核心原理

不使用套件的版本控制，依賴兩個內建機制：

```
版本控制 = 路由硬寫版號  +  Swagger 用 URL 路徑分流
```

| 機制 | 說明 |
|------|------|
| **`[Route("api/v1/[controller]")]`** | 直接把版本號寫進路由字串，ASP.NET Core 原生支援 |
| **`DocInclusionPredicate`** | Swashbuckle 內建的過濾器，依 URL 路徑決定端點歸屬哪份文件 |

---

## 套件需求

```bash
dotnet add package Swashbuckle.AspNetCore
```

僅需一個套件，**不需要** `Asp.Versioning.Mvc` 或 `Asp.Versioning.Mvc.ApiExplorer`。

---

## 專案結構

```
ApiVersioningManual/
├── Program.cs              ← 所有設定集中在這裡（無需額外 Swagger 輔助類別）
└── Controllers/
    ├── V1/
    │   └── DataController.cs   ← 路由：/api/v1/data/...
    └── V2/
        └── DataController.cs   ← 路由：/api/v2/data/...
```

---

## Controller 路由設定

版本號直接寫在 `[Route]` 字串裡，無需任何額外 Attribute。

**V1** — `Controllers/V1/DataController.cs`

```csharp
[ApiController]
[Route("api/v1/[controller]")]   // ← 版本號寫死，簡單直接
public class DataController : ControllerBase
{
    [HttpGet("GetData")]          // GET /api/v1/data/GetData
    [HttpGet("GetData/{id:int}")] // GET /api/v1/data/GetData/1
}
```

**V2** — `Controllers/V2/DataController.cs`

```csharp
[ApiController]
[Route("api/v2/[controller]")]   // ← 只改這一行就換版本
public class DataController : ControllerBase
{
    [HttpGet("GetData")]          // GET /api/v2/data/GetData
    [HttpGet("GetData/{id:int}")] // GET /api/v2/data/GetData/1
    [HttpGet("SearchData")]       // GET /api/v2/data/SearchData?keyword=  (V2 新增)
}
```

> 兩個 `DataController` 類別名稱相同，但命名空間（`V1` / `V2`）不同，  
> ASP.NET Core 路由系統會視為完全獨立的端點，不會衝突。

---

## Swagger 多版本設定

### `DocInclusionPredicate` — 關鍵所在

Swashbuckle 的 `DocInclusionPredicate` 讓你自訂「哪個端點要放進哪份文件」的邏輯。

```csharp
options.DocInclusionPredicate((docName, apiDesc) =>
    apiDesc.RelativePath?.Contains($"/{docName}/",
        StringComparison.OrdinalIgnoreCase) ?? false);
```

運作方式：

```
docName = "v1"
apiDesc.RelativePath = "api/v1/data/GetData"
                             ↑
                    Contains("/v1/") → true  → 放進 v1 文件

docName = "v1"
apiDesc.RelativePath = "api/v2/data/GetData"
                             ↑
                    Contains("/v1/") → false → 不放進 v1 文件
```

---

## Program.cs 完整設定

```csharp
builder.Services.AddControllers();

builder.Services.AddSwaggerGen(options =>
{
    // 步驟 1：手動宣告每個版本的文件資訊
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title       = "API Versioning Manual - V1",
        Version     = "v1",
        Description = "第一版 API：回傳基本產品資訊（id, name）。"
    });

    options.SwaggerDoc("v2", new OpenApiInfo
    {
        Title       = "API Versioning Manual - V2",
        Version     = "v2",
        Description = "第二版 API：回傳增強產品資訊（id, name, price, stock）。"
    });

    // 步驟 2：依 URL 路徑中的版本字串，將端點分配到對應文件
    options.DocInclusionPredicate((docName, apiDesc) =>
        apiDesc.RelativePath?.Contains($"/{docName}/",
            StringComparison.OrdinalIgnoreCase) ?? false);
});

// 步驟 3：中介軟體 — 為每個版本建立 Swagger UI 入口（手動列出）
app.UseSwagger();
app.UseSwaggerUI(ui =>
{
    ui.SwaggerEndpoint("/swagger/v1/swagger.json", "Demo API V1");
    ui.SwaggerEndpoint("/swagger/v2/swagger.json", "Demo API V2");
});
```

---

## 回應模型差異

**V1 — `ProductV1`**

```json
{ "id": 1, "name": "筆記型電腦" }
```

**V2 — `ProductV2`**

```json
{ "id": 1, "name": "筆記型電腦", "price": 35000, "stock": 10 }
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
# 啟動（自動開啟 Swagger UI）
dotnet run

# 或指定 port
dotnet run --urls "http://localhost:5200"

# 開啟 Swagger UI
http://localhost:5200/swagger

# curl 測試
curl http://localhost:5200/api/v1/data/GetData
curl http://localhost:5200/api/v2/data/GetData
curl "http://localhost:5200/api/v2/data/SearchData?keyword=鍵盤"
```

---

## 與套件版本的差異比較

| 比較項目 | 無套件（本專案）| 有套件（ApiVersioningDemo）|
|----------|:--------------:|:-------------------------:|
| 額外 NuGet 套件 | Swashbuckle 1 個 | Swashbuckle + Asp.Versioning 3 個 |
| Controller 版本標記 | 路由字串寫死 | `[ApiVersion("1.0")]` |
| Swagger 文件分流 | `DocInclusionPredicate` 手動判斷 | ApiExplorer 自動掃描 |
| 新增版本步驟 | 新 Controller + 手動加 `SwaggerDoc` | 新 Controller + 加 `[ApiVersion]` |
| URL / Header / QueryString 策略 | ❌ 僅支援 URL | ✅ 全部支援 |
| 標記版本為 Deprecated | ❌ 需自行在描述中寫 | ✅ `[ApiVersion("1.0", Deprecated = true)]` |
| Response Header 回報版本 | ❌ | ✅ `api-supported-versions: 1.0, 2.0` |
| 程式碼複雜度 | ⭐ 低 | ⭐⭐ 中 |

### 選擇建議

```
專案小、版本少、URL 路徑即可 → 無套件（本專案）✅
需要多策略、Deprecated 標記、跨版本共用 Controller → 有套件 ✅
```
