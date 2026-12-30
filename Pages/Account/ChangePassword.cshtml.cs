using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using ServiceMitra.Models.Auth;
using ServiceMitra.Repositories;
using ServiceMitra.Security;
using ServiceMitra.Services;

namespace ServiceMitra.Pages.Account;

public sealed class ChangePasswordModel : PageModel
{
    private readonly IUserAuthRepository _users;
    private readonly IPasswordHasher _passwordHasher;

    public ChangePasswordModel(IUserAuthRepository users, IPasswordHasher passwordHasher)
    {
        _users = users;
        _passwordHasher = passwordHasher;
    }

    [BindProperty]
    public PasswordInput Input { get; set; } = new();

    [TempData]
    public string? StatusMessage { get; set; }

    public void OnGet()
    {
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return Page();
        }

        var user = await _users.GetByEmailAsync(User.FindFirstValue(ClaimTypes.Email) ?? string.Empty, cancellationToken);
        if (user is null)
        {
            return Forbid();
        }

        var failures = await _users.CountRecentFailuresAsync(
            user.Email, HttpContext.ClientAddress(), LoginThrottle.WindowMinutes, cancellationToken);
        if (LoginThrottle.IsLocked(failures))
        {
            ModelState.AddModelError(string.Empty, $"Too many failed attempts. Try again in {LoginThrottle.WindowMinutes} minutes.");
            return Page();
        }

        var currentIsCorrect = _passwordHasher.Verify(Input.CurrentPassword, user.PasswordHash);

        await _users.AddAccessLogAsync(new AppUserAccessLogWrite
        {
            UserId = user.Id,
            Email = user.Email,
            EventType = "PasswordChange",
            IsSuccess = currentIsCorrect,
            Message = currentIsCorrect ? "Password changed." : "Current password was wrong.",
            IpAddress = HttpContext.ClientAddress(),
            UserAgent = Request.Headers.UserAgent.ToString()
        }, cancellationToken);

        if (!currentIsCorrect)
        {
            ModelState.AddModelError("Input.CurrentPassword", "Current password is not correct.");
            return Page();
        }

        var newHash = _passwordHasher.Hash(Input.NewPassword);
        await _users.UpdatePasswordHashAsync(user.Id, newHash, cancellationToken);

        // Keep this device signed in, with the same expiry, by refreshing its cookie.
        var session = await HttpContext.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        var identity = new ClaimsIdentity(
            User.Claims.Where(x => x.Type != PasswordStamp.ClaimType)
                .Append(new Claim(PasswordStamp.ClaimType, PasswordStamp.From(newHash))),
            CookieAuthenticationDefaults.AuthenticationScheme);

        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity),
            session.Properties);

        StatusMessage = "Your password has been changed.";
        return RedirectToPage();
    }

    public sealed class PasswordInput
    {
        [Required]
        [DataType(DataType.Password)]
        [Display(Name = "Current Password")]
        public string CurrentPassword { get; set; } = string.Empty;

        [Required]
        [MinLength(8)]
        [DataType(DataType.Password)]
        [Display(Name = "New Password")]
        public string NewPassword { get; set; } = string.Empty;

        [Required]
        [DataType(DataType.Password)]
        [Compare(nameof(NewPassword), ErrorMessage = "Passwords do not match.")]
        [Display(Name = "Confirm New Password")]
        public string ConfirmPassword { get; set; } = string.Empty;
    }
}
