using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using ServiceMitra.Models;

namespace ServiceMitra.Services;

public sealed class OrderTimelinePdfExporter : IOrderTimelinePdfExporter
{
    public byte[] Export(ServiceOrderDetails order)
    {
        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(24);
                page.DefaultTextStyle(x => x.FontSize(10));

                page.Header().Column(column =>
                {
                    column.Item().Text($"Order Timeline - {order.OrderNumber}").FontSize(18).SemiBold();
                    column.Item().Text($"Generated: {DateTime.Now:dd MMM yyyy HH:mm}").FontSize(9).FontColor(Colors.Grey.Darken2);
                });

                page.Content().Column(column =>
                {
                    column.Spacing(10);

                    column.Item().Border(1).BorderColor(Colors.Grey.Lighten2).Padding(10).Column(summary =>
                    {
                        summary.Spacing(4);
                        summary.Item().Text($"Customer: {order.CustomerName}");
                        summary.Item().Text($"Service: {order.ServiceTitle}");
                        summary.Item().Text($"Current Stage: {order.CurrentStageNo} - {order.CurrentStageName}");
                        if (!string.IsNullOrWhiteSpace(order.AssetType) || !string.IsNullOrWhiteSpace(order.AssetIdentifier))
                        {
                            summary.Item().Text($"Asset: {order.AssetType} {order.AssetIdentifier}".Trim());
                        }

                        if (order.ScheduledDate.HasValue)
                        {
                            summary.Item().Text($"Scheduled Date: {order.ScheduledDate:dd MMM yyyy}");
                        }

                        summary.Item().Text($"Created: {order.CreatedUtc:dd MMM yyyy HH:mm}");
                        if (!string.IsNullOrWhiteSpace(order.Notes))
                        {
                            summary.Item().Text($"Notes: {order.Notes}");
                        }
                    });

                    column.Item().Text("Stage Timeline").SemiBold().FontSize(12);

                    var history = order.StageHistory
                        .OrderByDescending(x => x.ChangedUtc)
                        .ThenByDescending(x => x.Id)
                        .ToList();

                    column.Item().Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.ConstantColumn(90);
                            columns.RelativeColumn(3);
                            columns.RelativeColumn(5);
                            columns.ConstantColumn(140);
                        });

                        table.Header(header =>
                        {
                            header.Cell().Element(CellHeader).Text("Stage");
                            header.Cell().Element(CellHeader).Text("Stage Name");
                            header.Cell().Element(CellHeader).Text("Remarks");
                            header.Cell().Element(CellHeader).Text("Changed At");
                        });

                        if (history.Count == 0)
                        {
                            table.Cell().ColumnSpan(4).Padding(6).Text("No stage history available.").FontColor(Colors.Grey.Darken1);
                        }
                        else
                        {
                            foreach (var item in history)
                            {
                                var colorHex = OrderStageCatalog.GetHexColor(item.StageNo);

                                table.Cell().Element(CellBody).Background(colorHex).Padding(4).Text($"Stage {item.StageNo}").FontColor(Colors.White).SemiBold();
                                table.Cell().Element(CellBody).Text(item.StageName);
                                table.Cell().Element(CellBody).Text(string.IsNullOrWhiteSpace(item.Remarks) ? "-" : item.Remarks);
                                table.Cell().Element(CellBody).Text(item.ChangedUtc.ToString("dd MMM yyyy HH:mm"));
                            }
                        }
                    });
                });

                page.Footer().AlignRight().Text(x =>
                {
                    x.CurrentPageNumber();
                    x.Span(" / ");
                    x.TotalPages();
                });
            });
        }).GeneratePdf();
    }

    private static IContainer CellHeader(IContainer container)
    {
        return container
            .Background(Colors.Grey.Lighten3)
            .Border(1)
            .BorderColor(Colors.Grey.Lighten2)
            .Padding(6)
            .DefaultTextStyle(x => x.SemiBold());
    }

    private static IContainer CellBody(IContainer container)
    {
        return container
            .BorderBottom(1)
            .BorderColor(Colors.Grey.Lighten3)
            .Padding(6);
    }
}
