using Asp.Versioning.ApiExplorer;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace ApiVersioningDemo.Swagger;

/// <summary>
/// 讓 SwaggerGen 為每個 API 版本自動產生一份獨立的 OpenAPI 文件。
/// 透過 IConfigureOptions 注入，可安全取得已初始化的服務。
/// </summary>
public class ConfigureSwaggerOptions(IApiVersionDescriptionProvider provider)
    : IConfigureOptions<SwaggerGenOptions>
{
    public void Configure(SwaggerGenOptions options)
    {
        // 每一個版本（v1、v2…）都建立一份獨立的 Swagger 文件
        foreach (var description in provider.ApiVersionDescriptions)
        {
            options.SwaggerDoc(description.GroupName, CreateApiInfo(description));
        }
    }

    private static OpenApiInfo CreateApiInfo(ApiVersionDescription description)
    {
        var info = new OpenApiInfo
        {
            Title = "API Versioning Demo",
            Version = description.ApiVersion.ToString(),
            Description = description.GroupName switch
            {
                "v1" => "第一版 API：回傳基本的產品資訊（id, name）。",
                "v2" => "第二版 API：回傳增強的產品資訊（id, name, price, stock），" +
                        "並新增 SearchData 端點。",
                _    => string.Empty
            }
        };

        // 若該版本已被標示為 Deprecated，在說明中加上警語
        if (description.IsDeprecated)
            info.Description += "  ⚠️ 此版本已棄用，請升級至較新版本。";

        return info;
    }
}
