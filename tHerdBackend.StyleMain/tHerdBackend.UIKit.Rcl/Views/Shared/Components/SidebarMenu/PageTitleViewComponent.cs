using tHerdBackend.Core.Interfaces.SYS;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

public class PageTitleViewComponent : ViewComponent
{
    private readonly ISysProgramConfigRepository _menu; 
    public PageTitleViewComponent(ISysProgramConfigRepository menu) => _menu = menu;

    /// <summary>
    /// 目前頁面在選單上的名稱；選單上沒有這一頁（新增、編輯、明細）時用 fallback
    /// </summary>
    public async Task<IViewComponentResult> InvokeAsync(string? fallback = null)
    {
        var area = RouteData.Values["area"]?.ToString()
                   ?? HttpContext.GetRouteValue("area")?.ToString() ?? "";
        var controller = RouteData.Values["controller"]?.ToString() ?? "";
        var action = RouteData.Values["action"]?.ToString() ?? "Index";

        var modules = await _menu.GetSidebarAsync();

        var current = modules
            .SelectMany(m => m.Items)
            .FirstOrDefault(i =>
                string.Equals(i.Area ?? "", area, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(i.Controller ?? "", controller, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(i.ActionName ?? "", action, StringComparison.OrdinalIgnoreCase));

        return Content(current?.ProgName ?? fallback ?? "");
    }
}
