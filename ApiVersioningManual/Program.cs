var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();

// ── Swagger：手動宣告兩份文件，完全不需要 Asp.Versioning 套件 ────────────────
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new Microsoft.OpenApi.Models.OpenApiInfo
    {
        Title       = "API Versioning Manual - V1",
        Version     = "v1",
        Description = "第一版 API：回傳基本產品資訊（id, name）。"
    });

    options.SwaggerDoc("v2", new Microsoft.OpenApi.Models.OpenApiInfo
    {
        Title       = "API Versioning Manual - V2",
        Version     = "v2",
        Description = "第二版 API：回傳增強產品資訊（id, name, price, stock），並新增 SearchData。"
    });

    // 關鍵：告訴 Swagger 每個端點要放進哪份文件
    // 只看 URL 路徑中是否含有版本字串，完全不依賴任何額外套件
    options.DocInclusionPredicate((docName, apiDesc) =>
        apiDesc.RelativePath?.Contains($"/{docName}/", StringComparison.OrdinalIgnoreCase) ?? false);
});

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(ui =>
    {
        ui.SwaggerEndpoint("/swagger/v1/swagger.json", "Demo API V1");
        ui.SwaggerEndpoint("/swagger/v2/swagger.json", "Demo API V2");
    });
}

app.UseHttpsRedirection();
app.MapControllers();
app.Run();
