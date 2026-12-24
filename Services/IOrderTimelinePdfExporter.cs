using ServiceMitra.Models;

namespace ServiceMitra.Services;

public interface IOrderTimelinePdfExporter
{
    byte[] Export(ServiceOrderDetails order);
}
