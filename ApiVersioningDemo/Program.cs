using ApiVersioningDemo.Swagger;
using Asp.Versioning.ApiExplorer;
using Microsoft.Extensions.Options;
using Swashbuckle.AspNetCore.SwaggerGen;

var builder = WebApplication.CreateBuilder(args);

// ── 1. 加入 Controller 支援 ──────────────────────────────────────────────────
builder.Services.AddControllers();

// ── 2. API 版本控制：透過 URL 路徑區分 v1 / v2 ─────────────────────────────
builder.Services.AddApiVersioning(options =>
{
    // 當呼叫端沒有指定版本時，預設使用 v1
    options.DefaultApiVersion = new Asp.Versioning.ApiVersion(1, 0);
    options.AssumeDefaultVersionWhenUnspecified = true;

    // 在 Response Header 回報目前使用的 API 版本
    options.ReportApiVersions = true;
})
.AddApiExplorer(options =>
{
    // 格式：v{major}[.{minor}]  → v1, v2
    options.GroupNameFormat = "'v'VVV";

    // 讓 Swagger 自動將路由樣板中的 {version} 替換為實際版號
    options.SubstituteApiVersionInUrl = true;
});

// ── 3. Swagger / OpenAPI ────────────────────────────────────────────────────
builder.Services.AddTransient<IConfigureOptions<SwaggerGenOptions>, ConfigureSwaggerOptions>();
builder.Services.AddSwaggerGen();

var app = builder.Build();

// ── 4. 中介軟體管線 ──────────────────────────────────────────────────────────
if (app.Environment.IsDevelopment())
{
    var apiVersionDescriptions = app.Services
        .GetRequiredService<IApiVersionDescriptionProvider>();

    app.UseSwagger();

    // 為每個版本產生獨立的 Swagger UI 下拉選單
    app.UseSwaggerUI(uiOptions =>
    {
        foreach (var description in apiVersionDescriptions.ApiVersionDescriptions)
        {
            uiOptions.SwaggerEndpoint(
                $"/swagger/{description.GroupName}/swagger.json",
                $"Demo API {description.GroupName.ToUpperInvariant()}");
        }
    });
}

app.UseHttpsRedirection();
app.MapControllers();
app.Run();
