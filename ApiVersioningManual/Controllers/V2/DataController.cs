using Microsoft.AspNetCore.Mvc;

namespace ApiVersioningManual.Controllers.V2;

public record ProductV2(int Id, string Name, decimal Price, int Stock);

[ApiController]
[Route("api/v2/[controller]")]   // ← 版本直接寫死在路由上，不需要任何套件
public class DataController : ControllerBase
{
    private static readonly List<ProductV2> _products =
    [
        new(1, "筆記型電腦", 35000m, 10),
        new(2, "無線滑鼠",    899m,  50),
        new(3, "機械鍵盤",   2500m,  25),
        new(4, "4K 螢幕",  12000m,   8),
    ];

    /// <summary>取得所有產品（V2：包含 id, name, price, stock）</summary>
    [HttpGet("GetData")]
    public ActionResult<IEnumerable<ProductV2>> GetData() => Ok(_products);

    /// <summary>依 id 取得單一產品（V2）</summary>
    [HttpGet("GetData/{id:int}")]
    public ActionResult<ProductV2> GetDataById(int id)
    {
        var product = _products.FirstOrDefault(p => p.Id == id);
        return product is null ? NotFound($"找不到 id={id} 的產品") : Ok(product);
    }

    /// <summary>關鍵字搜尋產品名稱（V2 新增端點）</summary>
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

    [HttpGet("SearchData1")]
    public ActionResult<IEnumerable<ProductV2>> SearchData1([FromQuery] string keyword)
    {
        if (string.IsNullOrWhiteSpace(keyword))
            return BadRequest("keyword 不可為空");

        var result = _products
            .Where(p => p.Name.Contains(keyword, StringComparison.OrdinalIgnoreCase))
            .ToList();

        return Ok(result);
    }
}
