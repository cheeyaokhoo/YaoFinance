using Microsoft.AspNetCore.Mvc.RazorPages;
using Iris_project.Services;

namespace Iris_project.Pages;

public class IndexModel(DashboardService dashboard) : PageModel
{
    public DashboardSummary Summary { get; private set; } = new();

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        Summary = await dashboard.GetSummaryAsync(DateTime.Today, cancellationToken);
    }
}
