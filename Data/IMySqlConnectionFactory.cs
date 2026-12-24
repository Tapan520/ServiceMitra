using MySqlConnector;

namespace ServiceMitra.Data;

public interface IMySqlConnectionFactory
{
    MySqlConnection CreateConnection();
}
