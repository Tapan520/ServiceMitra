namespace ServiceMitra.Models;

public static class OrderStageCatalog
{
    public const byte Min = 1;
    public const byte Max = 7;

    public static bool IsValid(byte stageNo) => stageNo >= Min && stageNo <= Max;

    public static IReadOnlyList<(byte StageNo, string Name)> All { get; } =
    [
        (1, "Order Received"),
        (2, "Inspection"),
        (3, "Quotation Shared"),
        (4, "Work In Progress"),
        (5, "Service Completed"),
        (6, "Billing & Payment"),
        (7, "Next Service Scheduled")
    ];

    public static string GetName(byte stageNo)
    {
        return All.FirstOrDefault(x => x.StageNo == stageNo).Name ?? "Unknown";
    }

    public static string GetBadgeCssClass(byte stageNo)
    {
        return stageNo switch
        {
            1 => "bg-secondary",
            2 => "bg-info text-dark",
            3 => "bg-primary",
            4 => "bg-warning text-dark",
            5 => "bg-success",
            6 => "bg-dark",
            7 => "bg-teal",
            _ => "bg-secondary"
        };
    }

    public static string GetHexColor(byte stageNo)
    {
        return stageNo switch
        {
            1 => "#6c757d",
            2 => "#0dcaf0",
            3 => "#0d6efd",
            4 => "#ffc107",
            5 => "#198754",
            6 => "#212529",
            7 => "#20c997",
            _ => "#6c757d"
        };
    }
}
