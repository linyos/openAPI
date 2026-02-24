using Microsoft.AspNetCore.Mvc;

namespace UserService.Controllers;

public record User(int Id, string Name, string Email, string Role);

/// <summary>
/// 使用者服務 API
/// </summary>
[ApiController]
[Route("api/users")]
public class UsersController : ControllerBase
{
    private static readonly List<User> _users =
    [
        new(1, "Alice",   "alice@example.com",   "Admin"),
        new(2, "Bob",     "bob@example.com",     "User"),
        new(3, "Charlie", "charlie@example.com", "User"),
    ];

    /// <summary>
    /// 取得所有使用者
    /// </summary>
    [HttpGet]
    public ActionResult<IEnumerable<User>> GetAll() => Ok(_users);

    /// <summary>
    /// 依 id 取得單一使用者
    /// </summary>
    [HttpGet("{id:int}")]
    public ActionResult<User> GetById(int id)
    {
        var user = _users.FirstOrDefault(u => u.Id == id);
        return user is null ? NotFound($"找不到 id={id} 的使用者") : Ok(user);
    }

    /// <summary>
    /// 依角色篩選使用者
    /// </summary>
    [HttpGet("filter")]
    public ActionResult<IEnumerable<User>> FilterByRole([FromQuery] string role)
        => Ok(_users.Where(u => u.Role.Equals(role, StringComparison.OrdinalIgnoreCase)));
}
