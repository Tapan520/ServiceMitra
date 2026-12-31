using System.Text.RegularExpressions;
using ServiceMitra.Models;

namespace ServiceMitra.Messaging;

public static partial class TemplateRenderer
{
    public static readonly string[] Tokens =
        ["customer_name", "shop_name", "service_type", "next_service_date", "occasion_name", "offer", "bill_number", "amount", "bill_details"];

    [GeneratedRegex(@"\{\{(\d+)\}\}")]
    private static partial Regex Placeholder();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();

    [GeneratedRegex("^[a-z0-9_]+$")]
    private static partial Regex MetaName();

    public static IReadOnlyList<string> Validate(MessageTemplate template)
    {
        var errors = new List<string>();
        var variables = template.VariableList;

        if (!MetaName().IsMatch(template.MetaTemplateName))
        {
            errors.Add("Meta template name may contain only lowercase letters, digits and underscores.");
        }

        var unknown = variables.Where(v => !Tokens.Contains(v)).ToList();
        if (unknown.Count > 0)
        {
            errors.Add($"Unknown variable(s): {string.Join(", ", unknown)}.");
        }

        if (template.OccasionType != OccasionTypes.Service && variables.Contains("next_service_date"))
        {
            errors.Add("next_service_date can be used only in service templates.");
        }

        if (template.OccasionType != OccasionTypes.Bill && variables.Any(v => v is "bill_number" or "amount" or "bill_details"))
        {
            errors.Add("bill_number, amount and bill_details can be used only in bill templates.");
        }

        var numbers = Placeholder().Matches(template.BodyText)
            .Select(m => int.TryParse(m.Groups[1].Value, out var n) ? n : 0)
            .Distinct()
            .Order()
            .ToList();

        if (!numbers.SequenceEqual(Enumerable.Range(1, variables.Count)))
        {
            errors.Add($"Body placeholders must be {{{{1}}}} to {{{{{variables.Count}}}}}, one for each variable listed.");
        }

        var body = template.BodyText.Trim();
        if (body.StartsWith("{{") || body.EndsWith("}}"))
        {
            errors.Add("Meta does not accept a body that starts or ends with a placeholder.");
        }

        return errors;
    }

    /// <summary>Values in {{1}}..{{n}} order. Meta rejects empty values, new lines and tabs.</summary>
    public static IReadOnlyList<string> BuildParameters(MessageTemplate template, IReadOnlyDictionary<string, string?> values)
    {
        return template.VariableList
            .Select(token =>
            {
                values.TryGetValue(token, out var value);
                var clean = Whitespace().Replace(value ?? string.Empty, " ").Trim();
                return clean.Length > 0 ? clean : Fallback(token);
            })
            .ToList();
    }

    public static string Render(string body, IReadOnlyList<string> parameters)
    {
        return Placeholder().Replace(body, match =>
            int.TryParse(match.Groups[1].Value, out var n) && n >= 1 && n <= parameters.Count
                ? parameters[n - 1]
                : match.Value);
    }

    private static string Fallback(string token) => token switch
    {
        "customer_name" => "Customer",
        "shop_name" => "our shop",
        "service_type" => "service",
        "next_service_date" => "soon",
        "occasion_name" => "special day",
        _ => "-"
    };
}
