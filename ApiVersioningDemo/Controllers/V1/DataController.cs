using Asp.Versioning;
using Microsoft.AspNetCore.Mvc;

namespace ApiVersioningDemo.Controllers.V1;

// ── V1 回應模型：只有基本欄位 ────────────────────────────────────────────────
public record ProductV1(int Id, string Name);

/// <summary>
/// V1 資料控制器
/// 路由：GET /api/v1/data
/// </summary>
[ApiController]
[ApiVersion("1.0")]                          // 宣告此 Controller 屬於版本 1.0
[Route("api/v{version:apiVersion}/[controller]")]  // URL 樣板：/api/v1/data
public class DataController : ControllerBase
{
    private static readonly List<ProductV1> _products =
    [
        new(1, "筆記型電腦"),
        new(2, "無線滑鼠"),
        new(3, "機械鍵盤"),
    ];

    /// <summary>
    /// 取得所有產品（V1：僅回傳 id 與 name）
    /// </summary>
    /// <returns>產品清單</returns>
    [HttpGet("GetData")]
    public ActionResult<IEnumerable<ProductV1>> GetData()
        => Ok(_products);

    /// <summary>
    /// 依 id 取得單一產品（V1）
    /// </summary>
    [HttpGet("GetData/{id:int}")]
    public ActionResult<ProductV1> GetDataById(int id)
    {
        var product = _products.FirstOrDefault(p => p.Id == id);
        return product is null ? NotFound($"找不到 id={id} 的產品") : Ok(product);
    }
}
