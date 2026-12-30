using Microsoft.AspNetCore.Mvc.RazorPages;

namespace ServiceMitra.Pages
{
    public class PrivacyModel : PageModel
    {
        private readonly IConfiguration _configuration;

        public PrivacyModel(IConfiguration configuration)
        {
            _configuration = configuration;
        }

        // Set Privacy__BusinessName, Privacy__ContactEmail and Privacy__Address on the server.
        public string BusinessName => _configuration["Privacy:BusinessName"] ?? "ServiceMitra";
        public string? ContactEmail => _configuration["Privacy:ContactEmail"];
        public string? Address => _configuration["Privacy:Address"];
    }
}
