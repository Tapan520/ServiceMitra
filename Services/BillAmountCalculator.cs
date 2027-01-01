using System.Globalization;
using System.Text.RegularExpressions;

namespace ServiceMitra.Services;

public static class BillAmountCalculator
{
    private static readonly Regex AmountRegex = new(@"(?<!\d)(?:\d{1,3}(?:,\d{3})+|\d+)(?:\.\d+)?(?!\d)", RegexOptions.Compiled);

    public static decimal ResolveAmount(decimal enteredAmount, string? notes)
    {
        if (enteredAmount > 0)
        {
            return enteredAmount;
        }

        return CalculateFromNotes(notes);
    }

    public static decimal CalculateFromNotes(string? notes)
    {
        if (string.IsNullOrWhiteSpace(notes))
        {
            return 0m;
        }

        var total = 0m;
        foreach (Match match in AmountRegex.Matches(notes))
        {
            var numericText = match.Value.Replace(",", string.Empty, StringComparison.Ordinal);
            if (decimal.TryParse(numericText, NumberStyles.Number, CultureInfo.InvariantCulture, out var value))
            {
                total += value;
            }
        }

        return decimal.Round(total, 2, MidpointRounding.AwayFromZero);
    }
}
