using Microsoft.AspNetCore.Mvc;

namespace OrderService.Controllers;

public record Order(int Id, string Product, int Quantity, decimal TotalPrice, string Status);

/// <summary>
/// 訂單服務 API
/// </summary>
[ApiController]
[Route("api/orders")]
public class OrdersController : ControllerBase
{
    private static readonly List<Order> _orders =
    [
        new(1, "筆記型電腦", 1, 35000m, "已出貨"),
        new(2, "無線滑鼠",   2,  1798m, "處理中"),
        new(3, "機械鍵盤",   1,  2500m, "已完成"),
    ];

    /// <summary>
    /// 取得所有訂單
    /// </summary>
    [HttpGet]
    public ActionResult<IEnumerable<Order>> GetAll() => Ok(_orders);

    /// <summary>
    /// 依 id 取得單一訂單
    /// </summary>
    [HttpGet("{id:int}")]
    public ActionResult<Order> GetById(int id)
    {
        var order = _orders.FirstOrDefault(o => o.Id == id);
        return order is null ? NotFound($"找不到 id={id} 的訂單") : Ok(order);
    }

    /// <summary>
    /// 依狀態篩選訂單
    /// </summary>
    [HttpGet("filter")]
    public ActionResult<IEnumerable<Order>> FilterByStatus([FromQuery] string status)
        => Ok(_orders.Where(o => o.Status.Contains(status)));
}
