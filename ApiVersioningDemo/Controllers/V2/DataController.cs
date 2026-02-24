using Asp.Versioning;
using Microsoft.AspNetCore.Mvc;

namespace ApiVersioningDemo.Controllers.V2;

// ── V2 回應模型：新增 Price 與 Stock 欄位 ───────────────────────────────────
public record ProductV2(int Id, string Name, decimal Price, int Stock);

/// <summary>
/// V2 資料控制器
/// 路由：GET /api/v2/data
/// </summary>
[ApiController]
[ApiVersion("2.0")]                          // 宣告此 Controller 屬於版本 2.0
[Route("api/v{version:apiVersion}/[controller]")]  // URL 樣板：/api/v2/data
public class DataController : ControllerBase
{
    private static readonly List<ProductV2> _products =
    [
        new(1, "筆記型電腦", 35000m, 10),
        new(2, "無線滑鼠",    899m,  50),
        new(3, "機械鍵盤",   2500m,  25),
        new(4, "4K 螢幕",  12000m,   8),  // V2 新增的產品
    ];

    /// <summary>
    /// 取得所有產品（V2：包含 id, name, price, stock）
    /// </summary>
    [HttpGet("GetData")]
    public ActionResult<IEnumerable<ProductV2>> GetData()
        => Ok(_products);

    /// <summary>
    /// 依 id 取得單一產品（V2）
    /// </summary>
    [HttpGet("GetData/{id:int}")]
    public ActionResult<ProductV2> GetDataById(int id)
    {
        var product = _products.FirstOrDefault(p => p.Id == id);
        return product is null ? NotFound($"找不到 id={id} 的產品") : Ok(product);
    }

    /// <summary>
    /// 關鍵字搜尋產品名稱（V2 新增端點）
    /// </summary>
    /// <param name="keyword">搜尋關鍵字</param>
    [HttpGet("SearchData")]
    public ActionResult<IEnumerable<ProductV2>> SearchData([FromQuery] string keyword)
    {
        if (string.IsNullOrWhiteSpace(keyword))
            return BadRequest("keyword 不可為空");

        var result = _products
            .Where(p => p.Name.Contains(keyword, StringComparison.OrdinalIgnoreCase))
            .ToList();

        return Ok(result);
    }
}
