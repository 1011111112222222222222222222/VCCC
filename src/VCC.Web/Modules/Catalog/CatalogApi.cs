using VCC.Contracts.Catalog;
using VCC.Contracts.Common;
using VCC.Web.Services;

namespace VCC.Web.Modules.Catalog;

public class CatalogApi(HttpClient http, AuthSession session) : ApiClientBase(http, session)
{
    public Task<ApiResult<List<string>>> CategoriesAsync() =>
        GetAsync<List<string>>("api/catalog/products/categories");

    public Task<ApiResult<PagedResult<ProductDto>>> ListAsync(ProductQuery q) =>
        GetAsync<PagedResult<ProductDto>>("api/catalog/products" + Qs(
            ("category", q.Category), ("search", q.Search), ("isRetail", q.IsRetail), ("featured", q.Featured),
            ("includeInactive", q.IncludeInactive ? true : null), ("page", q.Page), ("pageSize", q.PageSize)));

    public Task<ApiResult<ProductDto>> BySlugAsync(string slug) => GetAsync<ProductDto>($"api/catalog/products/by-slug/{Uri.EscapeDataString(slug)}");
    public Task<ApiResult<ProductDto>> ByIdAsync(string id) => GetAsync<ProductDto>($"api/catalog/products/{Uri.EscapeDataString(id)}");
    public Task<ApiResult<ProductDto>> CreateAsync(ProductDto p) => PostAsync<ProductDto>("api/catalog/products", p);
    public Task<ApiResult<ProductDto>> UpdateAsync(string id, ProductDto p) => PutAsync<ProductDto>($"api/catalog/products/{Uri.EscapeDataString(id)}", p);
    public Task<ApiResult<object>> DeleteAsync(string id) => SendAsync<object>(HttpMethod.Delete, $"api/catalog/products/{Uri.EscapeDataString(id)}");
    public Task<ApiResult<object>> SetActiveAsync(string id, bool v) => SendAsync<object>(HttpMethod.Patch, $"api/catalog/products/{Uri.EscapeDataString(id)}/active?value={v.ToString().ToLowerInvariant()}");

    // ---- Báo cáo doanh thu ----
    public Task<ApiResult<List<SalesRow>>> SalesReportAsync(int year) =>
        GetAsync<List<SalesRow>>($"api/reports/sales?year={year}");

    public Task<ApiResult<bool>> SaveCostAsync(CostRequest r) => PutAsync<bool>("api/reports/costs", r);
}