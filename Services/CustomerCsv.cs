using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using ServiceMitra.Models;

namespace ServiceMitra.Services;

public sealed record CustomerCsvRow(int Line, Customer Customer, string? Problem);

public static class CustomerCsv
{
    public const int MaxRows = 2000;

    public const string Header = "Name,Phone,WhatsApp,Email,ServiceType,Interests,DateOfBirth,Anniversary,DoNotSendWhatsApp,AgreedToOffers";

    private static readonly string[] DateFormats = ["yyyy-MM-dd", "d-M-yyyy", "d/M/yyyy"];

    /// <summary>Reads the file. Throws FormatException when the file as a whole cannot be used.</summary>
    public static List<CustomerCsvRow> Read(string text)
    {
        var firstLine = text.TrimStart('\uFEFF').Split('\n')[0];
        var separator = firstLine.Contains('\t') ? '\t' : firstLine.Contains(';') && !firstLine.Contains(',') ? ';' : ',';
        var records = Split(text.TrimStart('\uFEFF'), separator);
        if (records.Count < 2)
        {
            throw new FormatException("The file has no customer rows.");
        }

        var columns = records[0].Fields
            .Select((name, index) => (Key: name.Replace(" ", string.Empty).Trim().ToLowerInvariant(), index))
            .GroupBy(x => x.Key)
            .ToDictionary(x => x.Key, x => x.First().index);
        if (!columns.ContainsKey("name"))
        {
            throw new FormatException("The first row must be the column names, including Name. Use the template.");
        }

        if (records.Count - 1 > MaxRows)
        {
            throw new FormatException($"Import up to {MaxRows} customers at a time.");
        }

        var rows = new List<CustomerCsvRow>();
        foreach (var (line, fields) in records.Skip(1))
        {
            string Get(string column) =>
                columns.TryGetValue(column, out var i) && i < fields.Count ? fields[i].Trim() : string.Empty;

            var problems = new List<string>();

            string? Text(string column, int max)
            {
                var value = Get(column);
                if (value.Length > max)
                {
                    problems.Add($"{column} is longer than {max} characters");
                }

                return value.Length == 0 ? null : value;
            }

            DateTime? Date(string column, string label)
            {
                var value = Get(column);
                if (value.Length == 0)
                {
                    return null;
                }

                if (DateTime.TryParseExact(value, DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
                    && date.Year >= 1900 && date <= DateTime.UtcNow.AddDays(1))
                {
                    return date;
                }

                problems.Add($"{label} must be a past date as day-month-year, such as 25-08-1990");
                return null;
            }

            string? Number(string column, string label)
            {
                var value = Get(column);
                if (value.Length == 0)
                {
                    return null;
                }

                var digits = Regex.Replace(value, @"[\s\-()+]", string.Empty);
                if (digits.Length is < 10 or > 15 || !digits.All(char.IsAsciiDigit))
                {
                    problems.Add(value.Contains("E+", StringComparison.OrdinalIgnoreCase)
                        ? $"{label} was shortened by Excel. Format the column as Text and type it again"
                        : $"{label} must have 10 to 15 digits");
                    return null;
                }

                // A 10-digit Indian mobile number needs the country code to be reached on WhatsApp.
                return digits.Length == 10 && digits[0] is >= '6' and <= '9' ? "91" + digits : digits;
            }

            var customer = new Customer
            {
                FullName = Text("name", 150) ?? string.Empty,
                PhoneNumber = Number("phone", "Phone"),
                WhatsAppNumber = Number("whatsapp", "WhatsApp"),
                Email = Text("email", 150),
                ServiceType = Text("servicetype", 80),
                Interests = Text("interests", 300),
                DateOfBirth = Date("dateofbirth", "DateOfBirth"),
                AnniversaryDate = Date("anniversary", "Anniversary"),
                WhatsAppOptOut = Get("donotsendwhatsapp").ToLowerInvariant() is "yes" or "y" or "true" or "1",
                MarketingConsent = Get("agreedtooffers").ToLowerInvariant() is "yes" or "y" or "true" or "1"
            };

            if (customer.FullName.Length == 0)
            {
                problems.Add("Name is missing");
            }

            if (customer.Email is not null && !Regex.IsMatch(customer.Email, @"^[^@\s]+@[^@\s]+\.[^@\s]+$"))
            {
                problems.Add("Email is not valid");
            }

            if (problems.Count == 0 && customer.PhoneNumber is null && customer.WhatsAppNumber is null && customer.Email is null)
            {
                problems.Add("Give a phone number, WhatsApp number or email");
            }

            rows.Add(new CustomerCsvRow(line, customer, problems.Count == 0 ? null : string.Join("; ", problems)));
        }

        return rows;
    }

    /// <summary>Marks rows that repeat an existing customer or an earlier row.</summary>
    public static List<CustomerCsvRow> MarkDuplicates(List<CustomerCsvRow> rows, IEnumerable<Customer> existing)
    {
        var seen = new HashSet<string>(existing.SelectMany(Keys), StringComparer.OrdinalIgnoreCase);
        return rows.Select(row =>
        {
            if (row.Problem is not null)
            {
                return row;
            }

            var keys = Keys(row.Customer).ToList();
            if (keys.Any(seen.Contains))
            {
                return row with { Problem = "Already in your customers or repeated in this file" };
            }

            seen.UnionWith(keys);
            return row;
        }).ToList();
    }

    // Family members often share a number or email, so the name is part of the match.
    private static IEnumerable<string> Keys(Customer customer)
    {
        var name = customer.FullName.Trim();
        foreach (var number in new[] { customer.PhoneNumber, customer.WhatsAppNumber })
        {
            var digits = new string((number ?? string.Empty).Where(char.IsAsciiDigit).ToArray());
            if (digits.Length >= 10)
            {
                yield return $"{name}|{digits[^10..]}";
            }
        }

        if (!string.IsNullOrWhiteSpace(customer.Email))
        {
            yield return $"{name}|{customer.Email.Trim()}";
        }
    }

    private static List<(int Line, List<string> Fields)> Split(string text, char separator)
    {
        var records = new List<(int, List<string>)>();
        var fields = new List<string>();
        var field = new StringBuilder();
        var quoted = false;
        var line = 1;
        var start = 1;

        void EndRecord()
        {
            fields.Add(field.ToString());
            field.Clear();
            if (fields.Any(x => !string.IsNullOrWhiteSpace(x)))
            {
                records.Add((start, fields));
            }

            fields = new List<string>();
        }

        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c == '\n')
            {
                line++;
            }

            if (quoted)
            {
                if (c != '"')
                {
                    field.Append(c);
                }
                else if (i + 1 < text.Length && text[i + 1] == '"')
                {
                    field.Append('"');
                    i++;
                }
                else
                {
                    quoted = false;
                }
            }
            else if (c == '"' && field.Length == 0)
            {
                quoted = true;
            }
            else if (c == separator)
            {
                fields.Add(field.ToString());
                field.Clear();
            }
            else if (c == '\n')
            {
                EndRecord();
                start = line;
            }
            else if (c != '\r')
            {
                field.Append(c);
            }
        }

        if (quoted)
        {
            throw new FormatException("A quotation mark in the file is never closed.");
        }

        EndRecord();
        return records;
    }
}
