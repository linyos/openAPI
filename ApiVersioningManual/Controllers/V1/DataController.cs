using Microsoft.AspNetCore.Mvc;

namespace ApiVersioningManual.Controllers.V1;

public record ProductV1(int Id, string Name);

[ApiController]
[Route("api/v1/[controller]")]   // ← 版本直接寫死在路由上，不需要任何套件
public class DataController : ControllerBase
{
    private static readonly List<ProductV1> _products =
    [
        new(1, "筆記型電腦"),
        new(2, "無線滑鼠"),
        new(3, "機械鍵盤"),
    ];

    /// <summary>取得所有產品（V1：僅回傳 id 與 name）</summary>
    [HttpGet("GetData")]
    public ActionResult<IEnumerable<ProductV1>> GetData() => Ok(_products);

    /// <summary>依 id 取得單一產品（V1）</summary>
    [HttpGet("GetData/{id:int}")]
    public ActionResult<ProductV1> GetDataById(int id)
    {
        var product = _products.FirstOrDefault(p => p.Id == id);
        return product is null ? NotFound($"找不到 id={id} 的產品") : Ok(product);
    }
}
