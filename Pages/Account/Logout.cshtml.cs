using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using ServiceMitra.Models.Auth;
using ServiceMitra.Repositories;
using ServiceMitra.Security;

namespace ServiceMitra.Pages.Account;

public sealed class LogoutModel : PageModel
{
    private readonly IUserAuthRepository _userAuthRepository;

    public LogoutModel(IUserAuthRepository userAuthRepository)
    {
        _userAuthRepository = userAuthRepository;
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        var userIdClaim = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        var userEmail = User.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value;

        await _userAuthRepository.AddAccessLogAsync(new AppUserAccessLogWrite
        {
            UserId = long.TryParse(userIdClaim, out var userId) ? userId : null,
            Email = userEmail,
            EventType = "Logout",
            IsSuccess = true,
            Message = "Logout successful.",
            IpAddress = HttpContext.ClientAddress(),
            UserAgent = Request.Headers.UserAgent.ToString()
        }, cancellationToken);

        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToPage("/Account/Login");
    }
}
