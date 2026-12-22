
namespace VCC.Web.Services;

public class ApiKeyHandler : DelegatingHandler
{
    private readonly IConfiguration _configuration;

    public ApiKeyHandler(IConfiguration configuration)
    {
        _configuration = configuration;
    }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var apiKey = _configuration["Api:Key"];

        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new InvalidOperationException(
                "Api:Key chưa được cấu hình."
            );
        }

        request.Headers.Remove("X-Api-Key");

        request.Headers.Add("X-Api-Key", apiKey);

        return await base.SendAsync(
            request,
            cancellationToken
        );
    }
}
