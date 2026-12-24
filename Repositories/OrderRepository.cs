using ServiceMitra.Data;
using ServiceMitra.Models;

namespace ServiceMitra.Repositories;

public sealed class OrderRepository : IOrderRepository
{
    private readonly IMySqlConnectionFactory _connectionFactory;

    public OrderRepository(IMySqlConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<IReadOnlyList<ServiceOrderListItem>> GetRecentAsync(int take = 100, CancellationToken cancellationToken = default)
    {
        const string sql = @"
SELECT o.id,
       o.customer_id,
       c.full_name AS customer_name,
       o.order_number,
       o.service_title,
       o.asset_type,
       o.asset_identifier,
       o.current_stage_no,
       o.scheduled_date,
       o.notes,
       o.created_utc
FROM service_orders o
INNER JOIN customers c ON c.id = o.customer_id
ORDER BY o.id DESC
LIMIT @take;";

        var result = new List<ServiceOrderListItem>();

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.Parameters.AddWithValue("@take", take);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var assetTypeOrdinal = reader.GetOrdinal("asset_type");
            var assetIdentifierOrdinal = reader.GetOrdinal("asset_identifier");
            var scheduledDateOrdinal = reader.GetOrdinal("scheduled_date");
            var notesOrdinal = reader.GetOrdinal("notes");

            result.Add(new ServiceOrderListItem
            {
                Id = reader.GetInt64("id"),
                CustomerId = reader.GetInt64("customer_id"),
                CustomerName = reader.GetString("customer_name"),
                OrderNumber = reader.GetString("order_number"),
                ServiceTitle = reader.GetString("service_title"),
                AssetType = reader.IsDBNull(assetTypeOrdinal) ? null : reader.GetString(assetTypeOrdinal),
                AssetIdentifier = reader.IsDBNull(assetIdentifierOrdinal) ? null : reader.GetString(assetIdentifierOrdinal),
                CurrentStageNo = reader.GetByte("current_stage_no"),
                ScheduledDate = reader.IsDBNull(scheduledDateOrdinal) ? null : reader.GetDateTime(scheduledDateOrdinal),
                Notes = reader.IsDBNull(notesOrdinal) ? null : reader.GetString(notesOrdinal),
                CreatedUtc = reader.GetDateTime("created_utc")
            });
        }

        return result;
    }

    public async Task<IReadOnlyList<ServiceOrderListItem>> GetFilteredAsync(
        long? customerId,
        byte? stageNo,
        DateTime? fromDate,
        DateTime? toDate,
        int take = 200,
        CancellationToken cancellationToken = default)
    {
        var whereParts = new List<string>();

        if (customerId.HasValue && customerId.Value > 0)
        {
            whereParts.Add("o.customer_id = @customerId");
        }

        if (stageNo.HasValue && OrderStageCatalog.IsValid(stageNo.Value))
        {
            whereParts.Add("o.current_stage_no = @stageNo");
        }

        if (fromDate.HasValue)
        {
            whereParts.Add("DATE(o.created_utc) >= @fromDate");
        }

        if (toDate.HasValue)
        {
            whereParts.Add("DATE(o.created_utc) <= @toDate");
        }

        var whereSql = whereParts.Count == 0 ? string.Empty : $"WHERE {string.Join(" AND ", whereParts)}";

        var sql = $@"
SELECT o.id,
       o.customer_id,
       c.full_name AS customer_name,
       o.order_number,
       o.service_title,
       o.asset_type,
       o.asset_identifier,
       o.current_stage_no,
       o.scheduled_date,
       o.notes,
       o.created_utc
FROM service_orders o
INNER JOIN customers c ON c.id = o.customer_id
{whereSql}
ORDER BY o.id DESC
LIMIT @take;";

        var result = new List<ServiceOrderListItem>();

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.Parameters.AddWithValue("@take", take);

        if (customerId.HasValue && customerId.Value > 0)
        {
            command.Parameters.AddWithValue("@customerId", customerId.Value);
        }

        if (stageNo.HasValue && OrderStageCatalog.IsValid(stageNo.Value))
        {
            command.Parameters.AddWithValue("@stageNo", stageNo.Value);
        }

        if (fromDate.HasValue)
        {
            command.Parameters.AddWithValue("@fromDate", fromDate.Value.Date);
        }

        if (toDate.HasValue)
        {
            command.Parameters.AddWithValue("@toDate", toDate.Value.Date);
        }

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var assetTypeOrdinal = reader.GetOrdinal("asset_type");
            var assetIdentifierOrdinal = reader.GetOrdinal("asset_identifier");
            var scheduledDateOrdinal = reader.GetOrdinal("scheduled_date");
            var notesOrdinal = reader.GetOrdinal("notes");

            result.Add(new ServiceOrderListItem
            {
                Id = reader.GetInt64("id"),
                CustomerId = reader.GetInt64("customer_id"),
                CustomerName = reader.GetString("customer_name"),
                OrderNumber = reader.GetString("order_number"),
                ServiceTitle = reader.GetString("service_title"),
                AssetType = reader.IsDBNull(assetTypeOrdinal) ? null : reader.GetString(assetTypeOrdinal),
                AssetIdentifier = reader.IsDBNull(assetIdentifierOrdinal) ? null : reader.GetString(assetIdentifierOrdinal),
                CurrentStageNo = reader.GetByte("current_stage_no"),
                ScheduledDate = reader.IsDBNull(scheduledDateOrdinal) ? null : reader.GetDateTime(scheduledDateOrdinal),
                Notes = reader.IsDBNull(notesOrdinal) ? null : reader.GetString(notesOrdinal),
                CreatedUtc = reader.GetDateTime("created_utc")
            });
        }

        return result;
    }

    public async Task<ServiceOrderDetails?> GetByIdAsync(long id, CancellationToken cancellationToken = default)
    {
        const string orderSql = @"
SELECT o.id,
       o.customer_id,
       c.full_name AS customer_name,
       o.order_number,
       o.service_title,
       o.asset_type,
       o.asset_identifier,
       o.current_stage_no,
       o.scheduled_date,
       o.notes,
       o.created_utc,
       o.updated_utc
FROM service_orders o
INNER JOIN customers c ON c.id = o.customer_id
WHERE o.id = @id;";

        const string historySql = @"
SELECT id, order_id, stage_no, remarks, changed_utc
FROM service_order_stage_history
WHERE order_id = @orderId
ORDER BY changed_utc, id;";

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        ServiceOrderDetails? order = null;

        await using (var orderCommand = connection.CreateCommand())
        {
            orderCommand.CommandText = orderSql;
            orderCommand.Parameters.AddWithValue("@id", id);

            await using var reader = await orderCommand.ExecuteReaderAsync(cancellationToken);
            if (await reader.ReadAsync(cancellationToken))
            {
                var assetTypeOrdinal = reader.GetOrdinal("asset_type");
                var assetIdentifierOrdinal = reader.GetOrdinal("asset_identifier");
                var scheduledDateOrdinal = reader.GetOrdinal("scheduled_date");
                var notesOrdinal = reader.GetOrdinal("notes");

                order = new ServiceOrderDetails
                {
                    Id = reader.GetInt64("id"),
                    CustomerId = reader.GetInt64("customer_id"),
                    CustomerName = reader.GetString("customer_name"),
                    OrderNumber = reader.GetString("order_number"),
                    ServiceTitle = reader.GetString("service_title"),
                    AssetType = reader.IsDBNull(assetTypeOrdinal) ? null : reader.GetString(assetTypeOrdinal),
                    AssetIdentifier = reader.IsDBNull(assetIdentifierOrdinal) ? null : reader.GetString(assetIdentifierOrdinal),
                    CurrentStageNo = reader.GetByte("current_stage_no"),
                    ScheduledDate = reader.IsDBNull(scheduledDateOrdinal) ? null : reader.GetDateTime(scheduledDateOrdinal),
                    Notes = reader.IsDBNull(notesOrdinal) ? null : reader.GetString(notesOrdinal),
                    CreatedUtc = reader.GetDateTime("created_utc"),
                    UpdatedUtc = reader.GetDateTime("updated_utc")
                };
            }
        }

        if (order is null)
        {
            return null;
        }

        var history = new List<ServiceOrderStageHistoryItem>();
        await using (var historyCommand = connection.CreateCommand())
        {
            historyCommand.CommandText = historySql;
            historyCommand.Parameters.AddWithValue("@orderId", id);

            await using var reader = await historyCommand.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                var remarksOrdinal = reader.GetOrdinal("remarks");

                history.Add(new ServiceOrderStageHistoryItem
                {
                    Id = reader.GetInt64("id"),
                    OrderId = reader.GetInt64("order_id"),
                    StageNo = reader.GetByte("stage_no"),
                    Remarks = reader.IsDBNull(remarksOrdinal) ? null : reader.GetString(remarksOrdinal),
                    ChangedUtc = reader.GetDateTime("changed_utc")
                });
            }
        }

        order.StageHistory = history;
        return order;
    }

    public async Task<long> CreateAsync(
        long customerId,
        string? orderNumber,
        string serviceTitle,
        string? assetType,
        string? assetIdentifier,
        DateTime? scheduledDate,
        string? notes,
        CancellationToken cancellationToken = default)
    {
        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        const string insertOrderSql = @"
INSERT INTO service_orders (customer_id, order_number, service_title, asset_type, asset_identifier, current_stage_no, scheduled_date, notes)
VALUES (@customerId, @orderNumber, @serviceTitle, @assetType, @assetIdentifier, @stageNo, @scheduledDate, @notes);
SELECT LAST_INSERT_ID();";

        await using var insertOrder = connection.CreateCommand();
        insertOrder.Transaction = transaction;
        insertOrder.CommandText = insertOrderSql;
        insertOrder.Parameters.AddWithValue("@customerId", customerId);
        insertOrder.Parameters.AddWithValue("@orderNumber", string.IsNullOrWhiteSpace(orderNumber) ? GenerateOrderNumber() : orderNumber.Trim());
        insertOrder.Parameters.AddWithValue("@serviceTitle", serviceTitle.Trim());
        insertOrder.Parameters.AddWithValue("@assetType", assetType);
        insertOrder.Parameters.AddWithValue("@assetIdentifier", assetIdentifier);
        insertOrder.Parameters.AddWithValue("@stageNo", OrderStageCatalog.Min);
        insertOrder.Parameters.AddWithValue("@scheduledDate", scheduledDate?.Date);
        insertOrder.Parameters.AddWithValue("@notes", notes);

        var orderIdValue = await insertOrder.ExecuteScalarAsync(cancellationToken);
        var orderId = Convert.ToInt64(orderIdValue);

        await InsertHistoryAsync(connection, transaction, orderId, OrderStageCatalog.Min, "Order created.", cancellationToken);

        await transaction.CommitAsync(cancellationToken);
        return orderId;
    }

    public async Task UpdateStageAsync(long orderId, byte stageNo, string? remarks, CancellationToken cancellationToken = default)
    {
        if (!OrderStageCatalog.IsValid(stageNo))
        {
            throw new ArgumentOutOfRangeException(nameof(stageNo), "Order stage must be between 1 and 7.");
        }

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        const string updateSql = @"
UPDATE service_orders
SET current_stage_no = @stageNo
WHERE id = @id;";

        await using (var updateCommand = connection.CreateCommand())
        {
            updateCommand.Transaction = transaction;
            updateCommand.CommandText = updateSql;
            updateCommand.Parameters.AddWithValue("@id", orderId);
            updateCommand.Parameters.AddWithValue("@stageNo", stageNo);
            await updateCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await InsertHistoryAsync(connection, transaction, orderId, stageNo, remarks, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private static async Task InsertHistoryAsync(
        MySqlConnector.MySqlConnection connection,
        MySqlConnector.MySqlTransaction transaction,
        long orderId,
        byte stageNo,
        string? remarks,
        CancellationToken cancellationToken)
    {
        const string historySql = @"
INSERT INTO service_order_stage_history (order_id, stage_no, remarks)
VALUES (@orderId, @stageNo, @remarks);";

        await using var historyCommand = connection.CreateCommand();
        historyCommand.Transaction = transaction;
        historyCommand.CommandText = historySql;
        historyCommand.Parameters.AddWithValue("@orderId", orderId);
        historyCommand.Parameters.AddWithValue("@stageNo", stageNo);
        historyCommand.Parameters.AddWithValue("@remarks", string.IsNullOrWhiteSpace(remarks) ? null : remarks.Trim());
        await historyCommand.ExecuteNonQueryAsync(cancellationToken);
    }

    private static string GenerateOrderNumber()
    {
        return $"ORD-{DateTime.UtcNow:yyyyMMddHHmmssfff}";
    }
}
