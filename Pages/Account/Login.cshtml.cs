using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using ServiceMitra.Models.Auth;
using ServiceMitra.Repositories;
using ServiceMitra.Security;
using ServiceMitra.Services;

namespace ServiceMitra.Pages.Account;

[AllowAnonymous]
public sealed class LoginModel : PageModel
{
    private readonly IUserAuthRepository _userAuthRepository;
    private readonly IPasswordHasher _passwordHasher;

    public LoginModel(IUserAuthRepository userAuthRepository, IPasswordHasher passwordHasher)
    {
        _userAuthRepository = userAuthRepository;
        _passwordHasher = passwordHasher;
    }

    [BindProperty]
    public LoginInput Input { get; set; } = new();

    [BindProperty(SupportsGet = true)]
    public string? ReturnUrl { get; set; }

    [TempData]
    public string? StatusMessage { get; set; }

    public IActionResult OnGet()
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToPage("/Index");
        }

        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return Page();
        }

        var gate = LoginThrottle.GateFor(Input.Email);
        await gate.WaitAsync(cancellationToken);
        try
        {
            var failures = await _userAuthRepository.CountRecentFailuresAsync(
                Input.Email, HttpContext.ClientAddress(), LoginThrottle.WindowMinutes, cancellationToken);
            if (LoginThrottle.IsLocked(failures))
            {
                await _userAuthRepository.AddAccessLogAsync(new AppUserAccessLogWrite
                {
                    Email = Input.Email.Trim(),
                    EventType = "LoginBlocked",
                    IsSuccess = false,
                    Message = "Too many failed attempts.",
                    IpAddress = HttpContext.ClientAddress(),
                    UserAgent = Request.Headers.UserAgent.ToString()
                }, cancellationToken);

                ModelState.AddModelError(string.Empty, $"Too many failed attempts. Try again in {LoginThrottle.WindowMinutes} minutes.");
                return Page();
            }

            return await SignInAsync(cancellationToken);
        }
        finally
        {
            gate.Release();
        }
    }

    private async Task<IActionResult> SignInAsync(CancellationToken cancellationToken)
    {
        var user = await _userAuthRepository.GetByEmailAsync(Input.Email, cancellationToken);
        if (user is null || !_passwordHasher.Verify(Input.Password, user.PasswordHash))
        {
            await _userAuthRepository.AddAccessLogAsync(new AppUserAccessLogWrite
            {
                UserId = user?.Id,
                Email = Input.Email,
                EventType = "Login",
                IsSuccess = false,
                Message = "Invalid email or password.",
                IpAddress = HttpContext.ClientAddress(),
                UserAgent = Request.Headers.UserAgent.ToString()
            }, cancellationToken);

            ModelState.AddModelError(string.Empty, "Invalid email or password.");
            return Page();
        }

        if (!user.IsActive)
        {
            await _userAuthRepository.AddAccessLogAsync(new AppUserAccessLogWrite
            {
                UserId = user.Id,
                Email = user.Email,
                EventType = "Login",
                IsSuccess = false,
                Message = "Account is inactive.",
                IpAddress = HttpContext.ClientAddress(),
                UserAgent = Request.Headers.UserAgent.ToString()
            }, cancellationToken);

            ModelState.AddModelError(string.Empty, "Your account is inactive. Contact administrator.");
            return Page();
        }

        if (string.Equals(user.ApprovalStatus, UserApprovalStatuses.Pending, StringComparison.OrdinalIgnoreCase))
        {
            await _userAuthRepository.AddAccessLogAsync(new AppUserAccessLogWrite
            {
                UserId = user.Id,
                Email = user.Email,
                EventType = "Login",
                IsSuccess = false,
                Message = "Account is pending approval.",
                IpAddress = HttpContext.ClientAddress(),
                UserAgent = Request.Headers.UserAgent.ToString()
            }, cancellationToken);

            ModelState.AddModelError(string.Empty, "Your account is pending approval.");
            return Page();
        }

        if (string.Equals(user.ApprovalStatus, UserApprovalStatuses.Rejected, StringComparison.OrdinalIgnoreCase))
        {
            await _userAuthRepository.AddAccessLogAsync(new AppUserAccessLogWrite
            {
                UserId = user.Id,
                Email = user.Email,
                EventType = "Login",
                IsSuccess = false,
                Message = "Account registration was rejected.",
                IpAddress = HttpContext.ClientAddress(),
                UserAgent = Request.Headers.UserAgent.ToString()
            }, cancellationToken);

            ModelState.AddModelError(string.Empty, "Your account registration was rejected. Contact administrator.");
            return Page();
        }

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.FullName),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Role, user.RoleName),
            new(PasswordStamp.ClaimType, PasswordStamp.From(user.PasswordHash))
        };

        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));

        // The Android app adds this to its user agent. Its users stay signed in after closing it.
        var inApp = Request.Headers.UserAgent.ToString().Contains("ServiceMitraApp", StringComparison.Ordinal);

        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            principal,
            new AuthenticationProperties
            {
                IsPersistent = Input.RememberMe || inApp,
                AllowRefresh = true,
                ExpiresUtc = inApp ? DateTimeOffset.UtcNow.AddDays(30)
                    : Input.RememberMe ? DateTimeOffset.UtcNow.AddDays(14) : null
            });

        await _userAuthRepository.AddAccessLogAsync(new AppUserAccessLogWrite
        {
            UserId = user.Id,
            Email = user.Email,
            EventType = "Login",
            IsSuccess = true,
            Message = "Login successful.",
            IpAddress = HttpContext.ClientAddress(),
            UserAgent = Request.Headers.UserAgent.ToString()
        }, cancellationToken);

        if (!string.IsNullOrWhiteSpace(ReturnUrl) && Url.IsLocalUrl(ReturnUrl))
        {
            return LocalRedirect(ReturnUrl);
        }

        return RedirectToPage("/Index");
    }

    public sealed class LoginInput
    {
        [Required]
        [EmailAddress]
        public string Email { get; set; } = string.Empty;

        [Required]
        [DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;

        public bool RememberMe { get; set; }
    }
}
