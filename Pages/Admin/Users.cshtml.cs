using System.ComponentModel.DataAnnotations;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using ServiceMitra.Messaging;
using ServiceMitra.Models.Admin;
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

    private readonly IAdminPanelRepository _adminPanelRepository;
    private IReadOnlyList<ShopItem> _shops = [];

    public UsersModel(IUserAuthRepository userAuthRepository, IPasswordHasher passwordHasher, IAdminPanelRepository adminPanelRepository)
    {
        _adminPanelRepository = adminPanelRepository;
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

    [BindProperty(SupportsGet = true)]
    public string? UserSort { get; set; } = "created";

    [BindProperty(SupportsGet = true)]
    public string? UserSortDir { get; set; } = "desc";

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

        if (!await CanManageAsync(target, cancellationToken))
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

        if (!await CanManageAsync(target, cancellationToken))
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

        if (!await CanManageAsync(target, cancellationToken))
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

        if (!await CanManageAsync(target, cancellationToken))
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

    public async Task<IActionResult> OnPostDeleteLogsAsync(CancellationToken cancellationToken)
    {
        if (!IsSuperAdmin)
        {
            return Forbid();
        }

        var deleted = await _userAuthRepository.DeleteAccessLogsAsync(BuildLogQuery(), cancellationToken);
        StatusMessage = deleted == 1 ? "1 access log deleted." : $"{deleted} access logs deleted.";

        LogPage = 1;

        return RedirectToPage(new
        {
            LogSearch,
            LogEventType,
            LogResult,
            LogFromDate = LogFromDate?.ToString("yyyy-MM-dd"),
            LogToDate = LogToDate?.ToString("yyyy-MM-dd"),
            LogPage,
            LogPageSize,
            UserSort,
            UserSortDir
        });
    }

    private async Task LoadAsync(CancellationToken cancellationToken)
    {
        var users = await _userAuthRepository.GetUsersAsync(cancellationToken);
        Users = SortUsers(users);
        _shops = await _adminPanelRepository.GetShopsAsync(cancellationToken);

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

    public bool CanEdit(AppUserListItem target) =>
        target.RoleName == AppRoles.ShopOwner && CanManage(target);

    // Form posts arrive before the page is loaded, so read the shops before checking permission.
    private async Task<bool> CanManageAsync(AppUserListItem target, CancellationToken cancellationToken)
    {
        _shops = await _adminPanelRepository.GetShopsAsync(cancellationToken);
        return CanManage(target);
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

        // Customer logins belong to no shop. A shop owner must not have a shop under another Admin.
        return IsAdmin && (string.Equals(target.RoleName, AppRoles.Customer, StringComparison.OrdinalIgnoreCase)
            || (string.Equals(target.RoleName, AppRoles.ShopOwner, StringComparison.OrdinalIgnoreCase)
                && User.CanEditShopOwner(target.Id, _shops)));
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

    public string NextSortDirection(string column)
    {
        var normalizedColumn = Normalize(column) ?? "created";
        var normalizedSort = Normalize(UserSort) ?? "created";
        var normalizedDirection = NormalizeSortDirection(UserSortDir);

        return string.Equals(normalizedSort, normalizedColumn, StringComparison.OrdinalIgnoreCase)
            && string.Equals(normalizedDirection, "asc", StringComparison.OrdinalIgnoreCase)
            ? "desc"
            : "asc";
    }

    public string SortIndicator(string column)
    {
        var normalizedColumn = Normalize(column) ?? "created";
        var normalizedSort = Normalize(UserSort) ?? "created";

        if (!string.Equals(normalizedSort, normalizedColumn, StringComparison.OrdinalIgnoreCase))
        {
            return string.Empty;
        }

        return string.Equals(NormalizeSortDirection(UserSortDir), "asc", StringComparison.OrdinalIgnoreCase)
            ? " \u25B2"
            : " \u25BC";
    }

    private IReadOnlyList<AppUserListItem> SortUsers(IReadOnlyList<AppUserListItem> users)
    {
        var sortBy = (Normalize(UserSort) ?? "created").ToLowerInvariant();
        var sortDir = NormalizeSortDirection(UserSortDir);
        var ascending = string.Equals(sortDir, "asc", StringComparison.OrdinalIgnoreCase);

        IOrderedEnumerable<AppUserListItem> sorted = sortBy switch
        {
            "name" => ascending
                ? users.OrderBy(x => x.FullName, StringComparer.OrdinalIgnoreCase).ThenBy(x => x.Id)
                : users.OrderByDescending(x => x.FullName, StringComparer.OrdinalIgnoreCase).ThenByDescending(x => x.Id),
            "email" => ascending
                ? users.OrderBy(x => x.Email, StringComparer.OrdinalIgnoreCase).ThenBy(x => x.Id)
                : users.OrderByDescending(x => x.Email, StringComparer.OrdinalIgnoreCase).ThenByDescending(x => x.Id),
            "role" => ascending
                ? users.OrderBy(x => x.RoleName, StringComparer.OrdinalIgnoreCase).ThenBy(x => x.Id)
                : users.OrderByDescending(x => x.RoleName, StringComparer.OrdinalIgnoreCase).ThenByDescending(x => x.Id),
            "approval" => ascending
                ? users.OrderBy(x => x.ApprovalStatus, StringComparer.OrdinalIgnoreCase).ThenBy(x => x.Id)
                : users.OrderByDescending(x => x.ApprovalStatus, StringComparer.OrdinalIgnoreCase).ThenByDescending(x => x.Id),
            "active" => ascending
                ? users.OrderBy(x => x.IsActive).ThenBy(x => x.Id)
                : users.OrderByDescending(x => x.IsActive).ThenByDescending(x => x.Id),
            _ => ascending
                ? users.OrderBy(x => x.CreatedUtc).ThenBy(x => x.Id)
                : users.OrderByDescending(x => x.CreatedUtc).ThenByDescending(x => x.Id)
        };

        return sorted.ToList();
    }

    private static string NormalizeSortDirection(string? value)
    {
        return string.Equals(value, "asc", StringComparison.OrdinalIgnoreCase) ? "asc" : "desc";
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
