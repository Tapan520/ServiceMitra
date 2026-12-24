using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using ServiceMitra.Models;
using ServiceMitra.Repositories;

namespace ServiceMitra.Pages.Orders;

public sealed class IndexModel : PageModel
{
    private readonly ICustomerRepository _customerRepository;
    private readonly IOrderRepository _orderRepository;

    public IndexModel(ICustomerRepository customerRepository, IOrderRepository orderRepository)
    {
        _customerRepository = customerRepository;
        _orderRepository = orderRepository;
    }

    public IReadOnlyList<ServiceOrderListItem> Orders { get; private set; } = [];
    public List<SelectListItem> CustomerOptions { get; private set; } = [];
    public List<SelectListItem> StageOptions { get; private set; } = [];

    [BindProperty(SupportsGet = true)]
    [Display(Name = "Customer")]
    public long? FilterCustomerId { get; set; }

    [BindProperty(SupportsGet = true)]
    [Display(Name = "Stage")]
    public byte? FilterStageNo { get; set; }

    [BindProperty(SupportsGet = true)]
    [DataType(DataType.Date)]
    [Display(Name = "From Date")]
    public DateTime? FilterFromDate { get; set; }

    [BindProperty(SupportsGet = true)]
    [DataType(DataType.Date)]
    [Display(Name = "To Date")]
    public DateTime? FilterToDate { get; set; }

    [BindProperty]
    public CreateOrderInput CreateInput { get; set; } = new();

    [BindProperty]
    public UpdateOrderStageInput UpdateInput { get; set; } = new();

    [TempData]
    public string? StatusMessage { get; set; }

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        await LoadAsync(cancellationToken);
    }

    public async Task<IActionResult> OnPostCreateAsync(CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            await LoadAsync(cancellationToken);
            return Page();
        }

        await _orderRepository.CreateAsync(
            CreateInput.CustomerId,
            Normalize(CreateInput.OrderNumber),
            CreateInput.ServiceTitle,
            Normalize(CreateInput.AssetType),
            Normalize(CreateInput.AssetIdentifier),
            CreateInput.ScheduledDate,
            Normalize(CreateInput.Notes),
            cancellationToken);

        StatusMessage = "Order created in Stage 1.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostUpdateStageAsync(CancellationToken cancellationToken)
    {
        if (UpdateInput.OrderId <= 0)
        {
            ModelState.AddModelError("UpdateInput.OrderId", "Invalid order id.");
        }

        if (!OrderStageCatalog.IsValid(UpdateInput.StageNo))
        {
            ModelState.AddModelError("UpdateInput.StageNo", "Stage must be between 1 and 7.");
        }

        if (!ModelState.IsValid)
        {
            await LoadAsync(cancellationToken);
            return Page();
        }

        await _orderRepository.UpdateStageAsync(UpdateInput.OrderId, UpdateInput.StageNo, Normalize(UpdateInput.Remarks), cancellationToken);
        StatusMessage = $"Order moved to Stage {UpdateInput.StageNo}.";
        return RedirectToPage();
    }

    private async Task LoadAsync(CancellationToken cancellationToken)
    {
        var customers = await _customerRepository.GetAllAsync(cancellationToken: cancellationToken);
        CustomerOptions = customers
            .OrderBy(x => x.FullName)
            .Select(x => new SelectListItem(x.FullName, x.Id.ToString()))
            .ToList();

        CustomerOptions.Insert(0, new SelectListItem("All Customers", string.Empty));

        Orders = await _orderRepository.GetFilteredAsync(
            FilterCustomerId,
            FilterStageNo,
            FilterFromDate,
            FilterToDate,
            200,
            cancellationToken);

        StageOptions = OrderStageCatalog.All
            .Select(x => new SelectListItem($"{x.StageNo} - {x.Name}", x.StageNo.ToString()))
            .ToList();

        StageOptions.Insert(0, new SelectListItem("All Stages", string.Empty));
    }

    private static string? Normalize(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    public string GetStageBadgeClass(byte stageNo)
    {
        return OrderStageCatalog.GetBadgeCssClass(stageNo);
    }

    public sealed class CreateOrderInput
    {
        [Display(Name = "Customer")]
        [Range(1, long.MaxValue)]
        public long CustomerId { get; set; }

        [StringLength(50)]
        [Display(Name = "Order Number")]
        public string? OrderNumber { get; set; }

        [Required]
        [StringLength(120)]
        [Display(Name = "Service Title")]
        public string ServiceTitle { get; set; } = string.Empty;

        [StringLength(80)]
        [Display(Name = "Asset Type")]
        public string? AssetType { get; set; }

        [StringLength(100)]
        [Display(Name = "Asset Identifier")]
        public string? AssetIdentifier { get; set; }

        [DataType(DataType.Date)]
        [Display(Name = "Scheduled Date")]
        public DateTime? ScheduledDate { get; set; }

        [StringLength(500)]
        public string? Notes { get; set; }
    }

    public sealed class UpdateOrderStageInput
    {
        public long OrderId { get; set; }
        public byte StageNo { get; set; }

        [StringLength(500)]
        public string? Remarks { get; set; }
    }
}
