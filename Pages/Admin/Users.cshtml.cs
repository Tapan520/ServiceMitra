using System.ComponentModel.DataAnnotations;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using ServiceMitra.Models.Auth;
using ServiceMitra.Repositories;
using ServiceMitra.Security;
using ServiceMitra.Services;

namespace ServiceMitra.Pages.Admin;

[Authorize(Policy = "AdminOrSuperAdmin")]
public sealed class UsersModel : PageModel
{
    private const int DefaultPageSize = 25;
    private const int MaxCsvRows = 10000;

    private readonly IUserAuthRepository _userAuthRepository;
    private readonly IPasswordHasher _passwordHasher;

    public UsersModel(IUserAuthRepository userAuthRepository, IPasswordHasher passwordHasher)
    {
        _userAuthRepository = userAuthRepository;
        _passwordHasher = passwordHasher;
    }

    public IReadOnlyList<AppUserListItem> Users { get; private set; } = [];
    public IReadOnlyList<AppUserAccessLogItem> AccessLogs { get; private set; } = [];
    public int TotalLogCount { get; private set; }
    public int TotalPages { get; private set; } = 1;

    [BindProperty(SupportsGet = true)]
    public string? LogSearch { get; set; }

    [BindProperty(SupportsGet = true)]
    public string? LogEventType { get; set; }

    [BindProperty(SupportsGet = true)]
    public string? LogResult { get; set; } = "all";

    [BindProperty(SupportsGet = true)]
    [DataType(DataType.Date)]
    public DateTime? LogFromDate { get; set; }

    [BindProperty(SupportsGet = true)]
    [DataType(DataType.Date)]
    public DateTime? LogToDate { get; set; }

    [BindProperty(SupportsGet = true)]
    public int LogPage { get; set; } = 1;

    [BindProperty(SupportsGet = true)]
    public int LogPageSize { get; set; } = DefaultPageSize;

    [BindProperty]
    public CreateUserInput Input { get; set; } = new()
    {
        RoleName = AppRoles.ShopOwner
    };

    [TempData]
    public string? StatusMessage { get; set; }

    public bool IsSuperAdmin => User.IsInRole(AppRoles.SuperAdmin);
    public bool IsAdmin => User.IsInRole(AppRoles.Admin);

    public IReadOnlyList<string> AllowedRoles => IsSuperAdmin
        ? [AppRoles.Admin, AppRoles.ShopOwner]
        : [AppRoles.ShopOwner];

    public bool HasPreviousPage => LogPage > 1;
    public bool HasNextPage => LogPage < TotalPages;

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        await LoadAsync(cancellationToken);
    }

    public async Task<IActionResult> OnPostCreateAsync(CancellationToken cancellationToken)
    {
        var selectedRole = string.IsNullOrWhiteSpace(Input.RoleName)
            ? AppRoles.ShopOwner
            : Input.RoleName.Trim();

        if (!AllowedRoles.Contains(selectedRole, StringComparer.OrdinalIgnoreCase))
        {
            ModelState.AddModelError("Input.RoleName", "You are not allowed to create this role.");
        }

        if (!ModelState.IsValid)
        {
            await LoadAsync(cancellationToken);
            return Page();
        }

        var normalizedEmail = Input.Email.Trim().ToLowerInvariant();
        var existing = await _userAuthRepository.GetByEmailAsync(normalizedEmail, cancellationToken);
        if (existing is not null)
        {
            ModelState.AddModelError("Input.Email", "Email is already registered.");
            await LoadAsync(cancellationToken);
            return Page();
        }

        var passwordHash = _passwordHasher.Hash(Input.Password);

        await _userAuthRepository.CreateUserAsync(new CreateAppUserRequest
        {
            FullName = Input.FullName.Trim(),
            Email = normalizedEmail,
            PasswordHash = passwordHash,
            RoleName = selectedRole,
            IsActive = true,
            ApprovalStatus = UserApprovalStatuses.Approved,
            ApprovedByUserId = CurrentUserId,
            ApprovedUtc = DateTime.UtcNow
        }, cancellationToken);

        StatusMessage = $"{selectedRole} account created successfully.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostApproveAsync(long userId, CancellationToken cancellationToken)
    {
        var target = await _userAuthRepository.GetUserByIdAsync(userId, cancellationToken);
        if (target is null)
        {
            return NotFound();
        }

        if (!CanManage(target))
        {
            return Forbid();
        }

        await _userAuthRepository.SetUserApprovalStatusAsync(
            target.Id,
            UserApprovalStatuses.Approved,
            CurrentUserId,
            DateTime.UtcNow,
            cancellationToken);

        StatusMessage = $"{target.Email} approved.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostRejectAsync(long userId, CancellationToken cancellationToken)
    {
        var target = await _userAuthRepository.GetUserByIdAsync(userId, cancellationToken);
        if (target is null)
        {
            return NotFound();
        }

        if (!CanManage(target))
        {
            return Forbid();
        }

        await _userAuthRepository.SetUserApprovalStatusAsync(
            target.Id,
            UserApprovalStatuses.Rejected,
            CurrentUserId,
            DateTime.UtcNow,
            cancellationToken);

        StatusMessage = $"{target.Email} rejected.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostActivateAsync(long userId, CancellationToken cancellationToken)
    {
        var target = await _userAuthRepository.GetUserByIdAsync(userId, cancellationToken);
        if (target is null)
        {
            return NotFound();
        }

        if (!CanManage(target))
        {
            return Forbid();
        }

        await _userAuthRepository.SetUserActiveAsync(target.Id, true, cancellationToken);
        StatusMessage = $"{target.Email} activated.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostDeactivateAsync(long userId, CancellationToken cancellationToken)
    {
        var target = await _userAuthRepository.GetUserByIdAsync(userId, cancellationToken);
        if (target is null)
        {
            return NotFound();
        }

        if (!CanManage(target))
        {
            return Forbid();
        }

        if (CurrentUserId.HasValue && CurrentUserId.Value == target.Id)
        {
            StatusMessage = "You cannot deactivate your own account.";
            return RedirectToPage();
        }

        await _userAuthRepository.SetUserActiveAsync(target.Id, false, cancellationToken);
        StatusMessage = $"{target.Email} deactivated.";
        return RedirectToPage();
    }

    private async Task LoadAsync(CancellationToken cancellationToken)
    {
        Users = await _userAuthRepository.GetUsersAsync(cancellationToken);

        if (IsSuperAdmin)
        {
            var query = BuildLogQuery();
            TotalLogCount = await _userAuthRepository.CountAccessLogsAsync(query, cancellationToken);
            TotalPages = Math.Max(1, (int)Math.Ceiling(TotalLogCount / (double)query.PageSize));

            if (query.Page > TotalPages)
            {
                query.Page = TotalPages;
                LogPage = TotalPages;
            }

            AccessLogs = await _userAuthRepository.GetAccessLogsAsync(query, cancellationToken);
        }
    }

    public long? CurrentUserId
    {
        get
        {
            var raw = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            return long.TryParse(raw, out var value) ? value : null;
        }
    }

    public bool CanManage(AppUserListItem target)
    {
        if (string.Equals(target.RoleName, AppRoles.SuperAdmin, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (IsSuperAdmin)
        {
            return target.RoleName is AppRoles.Admin or AppRoles.ShopOwner or AppRoles.Customer;
        }

        return IsAdmin && (string.Equals(target.RoleName, AppRoles.ShopOwner, StringComparison.OrdinalIgnoreCase)
            || string.Equals(target.RoleName, AppRoles.Customer, StringComparison.OrdinalIgnoreCase));
    }

    public async Task<IActionResult> OnGetExportLogsCsvAsync(CancellationToken cancellationToken)
    {
        if (!IsSuperAdmin)
        {
            return Forbid();
        }

        var query = BuildLogQuery();
        var logs = await _userAuthRepository.GetAccessLogsForExportAsync(query, MaxCsvRows, cancellationToken);

        var csv = new StringBuilder();
        csv.AppendLine("Id,TimeUtc,Email,EventType,Result,IpAddress,Message");

        foreach (var log in logs)
        {
            csv.Append(Csv(log.Id.ToString())).Append(',')
               .Append(Csv(log.CreatedUtc.ToString("yyyy-MM-dd HH:mm:ss"))).Append(',')
               .Append(Csv(log.Email)).Append(',')
               .Append(Csv(log.EventType)).Append(',')
               .Append(Csv(log.IsSuccess ? "Success" : "Failed")).Append(',')
               .Append(Csv(log.IpAddress)).Append(',')
               .Append(Csv(log.Message))
               .AppendLine();
        }

        var fileName = $"access-logs-{DateTime.UtcNow:yyyyMMdd-HHmmss}.csv";
        return File(Encoding.UTF8.GetBytes(csv.ToString()), "text/csv", fileName);
    }

    private AppUserAccessLogQuery BuildLogQuery()
    {
        var query = new AppUserAccessLogQuery
        {
            Search = Normalize(LogSearch),
            EventType = Normalize(LogEventType),
            FromUtc = LogFromDate?.Date,
            ToUtc = LogToDate?.Date,
            Page = Math.Max(1, LogPage),
            PageSize = Math.Clamp(LogPageSize, 5, 100)
        };

        if (query.FromUtc.HasValue && query.ToUtc.HasValue && query.FromUtc > query.ToUtc)
        {
            (query.FromUtc, query.ToUtc) = (query.ToUtc, query.FromUtc);
        }

        query.IsSuccess = LogResult?.ToLowerInvariant() switch
        {
            "success" => true,
            "failed" => false,
            _ => null
        };

        return query;
    }

    private static string? Normalize(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    private static string Csv(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        var escaped = value.Replace("\"", "\"\"");
        return $"\"{escaped}\"";
    }

    public sealed class CreateUserInput
    {
        [Required]
        [StringLength(150)]
        [Display(Name = "Full Name")]
        public string FullName { get; set; } = string.Empty;

        [Required]
        [EmailAddress]
        [StringLength(150)]
        public string Email { get; set; } = string.Empty;

        [Required]
        [MinLength(8)]
        [DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;

        [Required]
        [Display(Name = "Role")]
        public string RoleName { get; set; } = AppRoles.ShopOwner;
    }
}
