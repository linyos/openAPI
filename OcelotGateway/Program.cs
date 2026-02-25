using MMLib.SwaggerForOcelot.DependencyInjection;
using Ocelot.DependencyInjection;
using Ocelot.Middleware;

var builder = WebApplication.CreateBuilder(args);

// ── 1. 載入 ocelot.json 路由設定 ────────────────────────────────────────────
builder.Configuration.AddOcelot();

// ── 2. 註冊 Ocelot + MMLib.SwaggerForOcelot ─────────────────────────────────
//      AddControllers 提供 IApiDescriptionGroupCollectionProvider，Swashbuckle 需要它
//      AddSwaggerGen 必須在 AddSwaggerForOcelot 之前呼叫
builder.Services.AddControllers();
builder.Services.AddOcelot();
builder.Services.AddSwaggerGen();
builder.Services.AddSwaggerForOcelot(builder.Configuration);

var app = builder.Build();

// ── 3. 修正 MMLib 缺少 Content-Type 的問題 ──────────────────────────────────
//      MMLib 的 /swagger/docs/{key}/{version} 端點沒有設定 Content-Type，
//      導致 Swagger UI 無法解析 JSON。用 OnStarting hook 在送出回應前補上。
app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/swagger"))
    {
        context.Response.OnStarting(() =>
        {
            context.Response.Headers.CacheControl = "no-store, no-cache, must-revalidate";
            context.Response.Headers.Pragma = "no-cache";
            context.Response.Headers.Expires = "0";
            return Task.CompletedTask;
        });
    }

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

// ── 4. 啟用 Swagger UI（聚合下游所有版本的文件）────────────────────────────
app.UseSwaggerForOcelotUI(opt =>
{
    // MMLib 會在此路徑產生轉換後的 swagger.json
    opt.PathToSwaggerGenerator = "/swagger/docs";
});

// ── 4. 啟動 Ocelot（必須是最後一個中介軟體）───────────────────────────────
await app.UseOcelot();
app.Run();
