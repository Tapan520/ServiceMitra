using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using ServiceMitra.Models;
using ServiceMitra.Repositories;
using ServiceMitra.Services;

namespace ServiceMitra.Pages.Orders;

public sealed class DetailsModel : PageModel
{
    private readonly IOrderRepository _orderRepository;
    private readonly IOrderTimelinePdfExporter _pdfExporter;

    public DetailsModel(IOrderRepository orderRepository, IOrderTimelinePdfExporter pdfExporter)
    {
        _orderRepository = orderRepository;
        _pdfExporter = pdfExporter;
    }

    public ServiceOrderDetails? Order { get; private set; }

    public async Task<IActionResult> OnGetAsync(long id, CancellationToken cancellationToken)
    {
        if (id <= 0)
        {
            return NotFound();
        }

        Order = await _orderRepository.GetByIdAsync(id, cancellationToken);
        if (Order is null)
        {
            return NotFound();
        }

        return Page();
    }

    public async Task<IActionResult> OnGetExportPdfAsync(long id, CancellationToken cancellationToken)
    {
        if (id <= 0)
        {
            return NotFound();
        }

        var order = await _orderRepository.GetByIdAsync(id, cancellationToken);
        if (order is null)
        {
            return NotFound();
        }

        var bytes = _pdfExporter.Export(order);
        var safeOrderNumber = string.IsNullOrWhiteSpace(order.OrderNumber) ? $"order-{order.Id}" : order.OrderNumber.Replace(' ', '-');
        return File(bytes, "application/pdf", $"{safeOrderNumber}-timeline.pdf");
    }

    public string GetStageBadgeClass(byte stageNo)
    {
        return OrderStageCatalog.GetBadgeCssClass(stageNo);
    }
}
