using MySqlConnector;
using Microsoft.Extensions.Options;
using ServiceMitra.Security;
using ServiceMitra.Services;

namespace ServiceMitra.Data;

public sealed class DatabaseInitializer : IDatabaseInitializer
{
    private readonly IMySqlConnectionFactory _connectionFactory;
    private readonly IPasswordHasher _passwordHasher;
    private readonly SuperAdminSeedOptions _superAdminSeedOptions;

    public DatabaseInitializer(
        IMySqlConnectionFactory connectionFactory,
        IPasswordHasher passwordHasher,
        IOptions<SuperAdminSeedOptions> superAdminSeedOptions)
    {
        _connectionFactory = connectionFactory;
        _passwordHasher = passwordHasher;
        _superAdminSeedOptions = superAdminSeedOptions.Value;
    }

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = @"
CREATE TABLE IF NOT EXISTS customers (
    id BIGINT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    owner_user_id BIGINT NULL,
    full_name VARCHAR(150) NOT NULL,
    phone_number VARCHAR(20) NULL,
    whatsapp_number VARCHAR(20) NULL,
    email VARCHAR(150) NULL,
    service_type VARCHAR(80) NULL,
    INDEX ix_customers_owner_user_id (owner_user_id),
    created_utc DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP
);

CREATE TABLE IF NOT EXISTS service_invoices (
    id BIGINT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    customer_id BIGINT NOT NULL,
    bill_number VARCHAR(60) NULL,
    amount DECIMAL(12,2) NOT NULL,
    service_date DATE NOT NULL,
    next_service_date DATE NULL,
    notes VARCHAR(500) NULL,
    created_utc DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT fk_service_invoices_customer FOREIGN KEY (customer_id) REFERENCES customers(id)
);

CREATE TABLE IF NOT EXISTS reminder_schedules (
    id BIGINT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    invoice_id BIGINT NOT NULL,
    customer_id BIGINT NOT NULL,
    channel VARCHAR(20) NOT NULL,
    template_key VARCHAR(60) NOT NULL,
    scheduled_for_utc DATETIME NOT NULL,
    status VARCHAR(20) NOT NULL,
    last_error VARCHAR(500) NULL,
    sent_utc DATETIME NULL,
    created_utc DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT fk_reminder_schedule_invoice FOREIGN KEY (invoice_id) REFERENCES service_invoices(id),
    CONSTRAINT fk_reminder_schedule_customer FOREIGN KEY (customer_id) REFERENCES customers(id)
);

CREATE TABLE IF NOT EXISTS outbound_messages (
    id BIGINT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    schedule_id BIGINT NOT NULL,
    customer_id BIGINT NOT NULL,
    channel VARCHAR(20) NOT NULL,
    destination VARCHAR(150) NULL,
    message_body TEXT NOT NULL,
    status VARCHAR(20) NOT NULL,
    provider_status VARCHAR(30) NULL,
    provider_message_id VARCHAR(120) NULL,
    delivered_utc DATETIME NULL,
    read_utc DATETIME NULL,
    error VARCHAR(500) NULL,
    updated_utc DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
    created_utc DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    INDEX ix_outbound_provider_message_id (provider_message_id),
    CONSTRAINT fk_outbound_schedule FOREIGN KEY (schedule_id) REFERENCES reminder_schedules(id),
    CONSTRAINT fk_outbound_customer FOREIGN KEY (customer_id) REFERENCES customers(id)
);

CREATE TABLE IF NOT EXISTS inbound_whatsapp_messages (
    id BIGINT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    provider_message_id VARCHAR(120) NULL,
    wa_id VARCHAR(40) NULL,
    from_number VARCHAR(30) NULL,
    customer_id BIGINT NULL,
    profile_name VARCHAR(150) NULL,
    message_type VARCHAR(40) NOT NULL,
    message_text TEXT NULL,
    message_utc DATETIME NULL,
    raw_payload LONGTEXT NULL,
    created_utc DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    INDEX ix_inbound_provider_message_id (provider_message_id),
    INDEX ix_inbound_from_number (from_number),
    INDEX ix_inbound_created_utc (created_utc),
    CONSTRAINT fk_inbound_customer FOREIGN KEY (customer_id) REFERENCES customers(id)
);

CREATE TABLE IF NOT EXISTS scheduled_messages (
    id BIGINT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    customer_id BIGINT NOT NULL,
    title VARCHAR(150) NOT NULL,
    channel VARCHAR(20) NOT NULL,
    subject VARCHAR(200) NULL,
    message_body VARCHAR(1000) NOT NULL,
    frequency VARCHAR(20) NOT NULL,
    next_run_utc DATETIME NOT NULL,
    end_utc DATETIME NULL,
    is_active TINYINT(1) NOT NULL DEFAULT 1,
    last_sent_utc DATETIME NULL,
    last_error VARCHAR(500) NULL,
    created_utc DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT fk_scheduled_messages_customer FOREIGN KEY (customer_id) REFERENCES customers(id),
    INDEX ix_scheduled_messages_due (is_active, next_run_utc)
);

CREATE TABLE IF NOT EXISTS scheduled_message_logs (
    id BIGINT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    schedule_id BIGINT NOT NULL,
    customer_id BIGINT NOT NULL,
    channel VARCHAR(20) NOT NULL,
    destination VARCHAR(150) NULL,
    message_body TEXT NOT NULL,
    status VARCHAR(20) NOT NULL,
    provider_message_id VARCHAR(120) NULL,
    error VARCHAR(500) NULL,
    created_utc DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT fk_scheduled_message_logs_schedule FOREIGN KEY (schedule_id) REFERENCES scheduled_messages(id),
    CONSTRAINT fk_scheduled_message_logs_customer FOREIGN KEY (customer_id) REFERENCES customers(id),
    INDEX ix_scheduled_message_logs_schedule (schedule_id, created_utc)
);

CREATE TABLE IF NOT EXISTS service_orders (
    id BIGINT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    customer_id BIGINT NOT NULL,
    order_number VARCHAR(50) NOT NULL,
    service_title VARCHAR(120) NOT NULL,
    asset_type VARCHAR(80) NULL,
    asset_identifier VARCHAR(100) NULL,
    current_stage_no TINYINT NOT NULL,
    scheduled_date DATE NULL,
    notes VARCHAR(500) NULL,
    created_utc DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_utc DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
    CONSTRAINT fk_service_orders_customer FOREIGN KEY (customer_id) REFERENCES customers(id),
    CONSTRAINT uq_service_orders_order_number UNIQUE (order_number)
);

CREATE TABLE IF NOT EXISTS service_order_stage_history (
    id BIGINT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    order_id BIGINT NOT NULL,
    stage_no TINYINT NOT NULL,
    remarks VARCHAR(500) NULL,
    changed_utc DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT fk_order_stage_history_order FOREIGN KEY (order_id) REFERENCES service_orders(id)
);

CREATE TABLE IF NOT EXISTS app_users (
    id BIGINT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    full_name VARCHAR(150) NOT NULL,
    email VARCHAR(150) NOT NULL,
    password_hash VARCHAR(500) NOT NULL,
    role_name VARCHAR(50) NOT NULL,
    is_active TINYINT(1) NOT NULL DEFAULT 1,
    approval_status VARCHAR(20) NOT NULL DEFAULT 'Approved',
    approved_by_user_id BIGINT NULL,
    approved_utc DATETIME NULL,
    created_utc DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_utc DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
    CONSTRAINT uq_app_users_email UNIQUE (email),
    CONSTRAINT fk_app_users_approved_by FOREIGN KEY (approved_by_user_id) REFERENCES app_users(id)
);

CREATE TABLE IF NOT EXISTS app_user_access_logs (
    id BIGINT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    user_id BIGINT NULL,
    email VARCHAR(150) NULL,
    event_type VARCHAR(50) NOT NULL,
    is_success TINYINT(1) NOT NULL,
    message VARCHAR(300) NULL,
    ip_address VARCHAR(80) NULL,
    user_agent VARCHAR(300) NULL,
    created_utc DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    INDEX ix_access_logs_created_utc (created_utc),
    CONSTRAINT fk_access_logs_user FOREIGN KEY (user_id) REFERENCES app_users(id)
);

CREATE TABLE IF NOT EXISTS system_settings (
    setting_key VARCHAR(100) NOT NULL PRIMARY KEY,
    setting_value TEXT NULL,
    updated_utc DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP
);

CREATE TABLE IF NOT EXISTS shops (
    id BIGINT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    shop_name VARCHAR(150) NOT NULL,
    admin_user_id BIGINT NOT NULL,
    shop_owner_user_id BIGINT NULL,
    is_active TINYINT(1) NOT NULL DEFAULT 1,
    created_utc DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT fk_shops_admin_user FOREIGN KEY (admin_user_id) REFERENCES app_users(id),
    CONSTRAINT fk_shops_owner_user FOREIGN KEY (shop_owner_user_id) REFERENCES app_users(id),
    CONSTRAINT uq_shops_owner UNIQUE (shop_owner_user_id),
    INDEX ix_shops_admin_user_id (admin_user_id)
);

CREATE TABLE IF NOT EXISTS message_templates (
    id BIGINT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    owner_user_id BIGINT NOT NULL DEFAULT 0,
    display_name VARCHAR(120) NOT NULL,
    occasion_type VARCHAR(20) NOT NULL,
    meta_template_name VARCHAR(120) NOT NULL,
    language_code VARCHAR(10) NOT NULL,
    category VARCHAR(20) NOT NULL,
    body_text VARCHAR(1024) NOT NULL,
    variables VARCHAR(200) NOT NULL,
    email_subject VARCHAR(200) NULL,
    status VARCHAR(20) NOT NULL,
    created_by_user_id BIGINT NULL,
    created_utc DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT uq_message_templates_owner UNIQUE (owner_user_id, occasion_type, meta_template_name, language_code)
);

-- owner_user_id 0 holds the platform defaults, used for customers without a shop owner.
CREATE TABLE IF NOT EXISTS shop_occasion_settings (
    owner_user_id BIGINT NOT NULL,
    occasion_type VARCHAR(20) NOT NULL,
    template_id BIGINT NOT NULL,
    send_whatsapp TINYINT(1) NOT NULL DEFAULT 1,
    send_sms TINYINT(1) NOT NULL DEFAULT 0,
    send_email TINYINT(1) NOT NULL DEFAULT 0,
    send_time TIME NOT NULL DEFAULT '10:00:00',
    offer_text VARCHAR(200) NULL,
    is_enabled TINYINT(1) NOT NULL DEFAULT 1,
    PRIMARY KEY (owner_user_id, occasion_type),
    CONSTRAINT fk_occasion_settings_template FOREIGN KEY (template_id) REFERENCES message_templates(id)
);

CREATE TABLE IF NOT EXISTS shop_special_occasions (
    id BIGINT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    owner_user_id BIGINT NOT NULL,
    title VARCHAR(120) NOT NULL,
    occasion_date DATE NOT NULL,
    repeats_yearly TINYINT(1) NOT NULL DEFAULT 0,
    template_id BIGINT NOT NULL,
    send_whatsapp TINYINT(1) NOT NULL DEFAULT 1,
    send_sms TINYINT(1) NOT NULL DEFAULT 0,
    send_email TINYINT(1) NOT NULL DEFAULT 0,
    send_time TIME NOT NULL DEFAULT '10:00:00',
    offer_text VARCHAR(200) NULL,
    created_utc DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT fk_special_occasions_template FOREIGN KEY (template_id) REFERENCES message_templates(id),
    INDEX ix_special_occasions_owner (owner_user_id)
);

CREATE TABLE IF NOT EXISTS occasion_dispatch_log (
    customer_id BIGINT NOT NULL,
    occasion_key VARCHAR(40) NOT NULL,
    occasion_year INT NOT NULL,
    channel VARCHAR(20) NOT NULL,
    status VARCHAR(20) NOT NULL,
    attempts INT NOT NULL DEFAULT 1,
    error VARCHAR(500) NULL,
    updated_utc DATETIME NOT NULL,
    PRIMARY KEY (customer_id, occasion_key, occasion_year, channel),
    CONSTRAINT fk_occasion_log_customer FOREIGN KEY (customer_id) REFERENCES customers(id)
);

CREATE TABLE IF NOT EXISTS customer_consent_log (
    id BIGINT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    customer_id BIGINT NOT NULL,
    consented TINYINT(1) NOT NULL,
    source VARCHAR(80) NOT NULL,
    changed_by_user_id BIGINT NULL,
    created_utc DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT fk_consent_log_customer FOREIGN KEY (customer_id) REFERENCES customers(id),
    INDEX ix_consent_log_customer (customer_id)
);

-- Kept apart from the message log, so deleting a customer does not give messages back to the shop.
CREATE TABLE IF NOT EXISTS shop_message_usage (
    owner_user_id BIGINT NOT NULL,
    period CHAR(7) NOT NULL,
    used INT NOT NULL DEFAULT 0,
    PRIMARY KEY (owner_user_id, period)
);

CREATE TABLE IF NOT EXISTS shop_whatsapp_accounts (
    owner_user_id BIGINT NOT NULL PRIMARY KEY,
    phone_number_id VARCHAR(30) NOT NULL,
    business_account_id VARCHAR(30) NOT NULL,
    access_token_enc TEXT NOT NULL,
    app_secret_enc TEXT NULL,
    display_number VARCHAR(30) NULL,
    verified_name VARCHAR(150) NULL,
    quality_rating VARCHAR(20) NULL,
    is_active TINYINT(1) NOT NULL DEFAULT 1,
    last_checked_utc DATETIME NOT NULL,
    updated_by_user_id BIGINT NULL,
    CONSTRAINT uq_shop_whatsapp_phone UNIQUE (phone_number_id),
    CONSTRAINT uq_shop_whatsapp_waba UNIQUE (business_account_id),
    CONSTRAINT fk_shop_whatsapp_owner FOREIGN KEY (owner_user_id) REFERENCES app_users(id)
);

-- Samples only. Submit the same text in Meta WhatsApp Manager, then mark them Approved.
INSERT INTO message_templates (display_name, occasion_type, meta_template_name, language_code, category, body_text, variables, email_subject, status)
SELECT * FROM (
    SELECT 'Service reminder' AS a, 'service' AS b, 'service_reminder' AS c, 'en' AS d, 'UTILITY' AS e,
           'Hi {{1}}, your {{2}} at {{3}} is due on {{4}}. Reply to book a time.' AS f,
           'customer_name,service_type,shop_name,next_service_date' AS g, 'Service reminder' AS h, 'Draft' AS i
    UNION ALL SELECT 'Birthday wishes', 'birthday', 'birthday_wishes', 'en', 'MARKETING',
           'Happy birthday {{1}}! Warm wishes from all of us at {{2}}.', 'customer_name,shop_name', 'Happy Birthday', 'Draft'
    UNION ALL SELECT 'Anniversary wishes', 'anniversary', 'anniversary_wishes', 'en', 'MARKETING',
           'Happy anniversary {{1}}! Best wishes from all of us at {{2}}.', 'customer_name,shop_name', 'Happy Anniversary', 'Draft'
    UNION ALL SELECT 'Festival greeting', 'festival', 'festival_greeting', 'en', 'MARKETING',
           'Hi {{1}}, warm wishes for {{2}} from {{3}}. We look forward to seeing you.', 'customer_name,occasion_name,shop_name', 'Season''s Greetings', 'Draft'
) AS seed
WHERE NOT EXISTS (SELECT 1 FROM message_templates);

";

        await command.ExecuteNonQueryAsync(cancellationToken);

        await EnsureColumnExistsAsync(
            connection,
            "app_users",
            "approval_status",
            "ALTER TABLE app_users ADD COLUMN approval_status VARCHAR(20) NOT NULL DEFAULT 'Approved';",
            cancellationToken);

        await EnsureColumnExistsAsync(
            connection,
            "app_users",
            "approved_by_user_id",
            "ALTER TABLE app_users ADD COLUMN approved_by_user_id BIGINT NULL;",
            cancellationToken);

        await EnsureColumnExistsAsync(
            connection,
            "app_users",
            "approved_utc",
            "ALTER TABLE app_users ADD COLUMN approved_utc DATETIME NULL;",
            cancellationToken);

        await EnsureColumnExistsAsync(
            connection,
            "customers",
            "owner_user_id",
            "ALTER TABLE customers ADD COLUMN owner_user_id BIGINT NULL;",
            cancellationToken);

        await EnsureColumnExistsAsync(
            connection,
            "outbound_messages",
            "provider_status",
            "ALTER TABLE outbound_messages ADD COLUMN provider_status VARCHAR(30) NULL;",
            cancellationToken);

        await EnsureColumnExistsAsync(
            connection,
            "outbound_messages",
            "delivered_utc",
            "ALTER TABLE outbound_messages ADD COLUMN delivered_utc DATETIME NULL;",
            cancellationToken);

        await EnsureColumnExistsAsync(
            connection,
            "outbound_messages",
            "read_utc",
            "ALTER TABLE outbound_messages ADD COLUMN read_utc DATETIME NULL;",
            cancellationToken);

        await EnsureColumnExistsAsync(
            connection,
            "outbound_messages",
            "updated_utc",
            "ALTER TABLE outbound_messages ADD COLUMN updated_utc DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP;",
            cancellationToken);

        await EnsureColumnExistsAsync(
            connection,
            "customers",
            "date_of_birth",
            "ALTER TABLE customers ADD COLUMN date_of_birth DATE NULL;",
            cancellationToken);

        await EnsureColumnExistsAsync(
            connection,
            "customers",
            "anniversary_date",
            "ALTER TABLE customers ADD COLUMN anniversary_date DATE NULL;",
            cancellationToken);

        await EnsureColumnExistsAsync(
            connection,
            "customers",
            "whatsapp_opt_out",
            "ALTER TABLE customers ADD COLUMN whatsapp_opt_out TINYINT(1) NOT NULL DEFAULT 0;",
            cancellationToken);

        // Occasion greetings are logged here too and have no reminder schedule.
        await using (var checkCommand = connection.CreateCommand())
        {
            checkCommand.CommandText = @"
SELECT IS_NULLABLE FROM information_schema.COLUMNS
WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'outbound_messages' AND COLUMN_NAME = 'schedule_id';";

            if (Convert.ToString(await checkCommand.ExecuteScalarAsync(cancellationToken)) == "NO")
            {
                await using var nullableCommand = connection.CreateCommand();
                nullableCommand.CommandText = "ALTER TABLE outbound_messages MODIFY schedule_id BIGINT NULL;";
                await nullableCommand.ExecuteNonQueryAsync(cancellationToken);
            }
        }

        await EnsureColumnExistsAsync(
            connection,
            "customers",
            "interests",
            "ALTER TABLE customers ADD COLUMN interests VARCHAR(300) NULL;",
            cancellationToken);

        await EnsureColumnExistsAsync(
            connection,
            "scheduled_messages",
            "template_id",
            "ALTER TABLE scheduled_messages ADD COLUMN template_id BIGINT NULL;",
            cancellationToken);

        await EnsureColumnExistsAsync(
            connection,
            "scheduled_messages",
            "offer_text",
            "ALTER TABLE scheduled_messages ADD COLUMN offer_text VARCHAR(200) NULL;",
            cancellationToken);

        await EnsureColumnExistsAsync(
            connection,
            "scheduled_messages",
            "attempts",
            "ALTER TABLE scheduled_messages ADD COLUMN attempts INT NOT NULL DEFAULT 0;",
            cancellationToken);

        await EnsureColumnExistsAsync(
            connection,
            "message_templates",
            "owner_user_id",
            "ALTER TABLE message_templates ADD COLUMN owner_user_id BIGINT NOT NULL DEFAULT 0;",
            cancellationToken);

        await EnsureIndexExistsAsync(
            connection,
            "message_templates",
            "uq_message_templates_owner",
            "ALTER TABLE message_templates ADD CONSTRAINT uq_message_templates_owner UNIQUE (owner_user_id, occasion_type, meta_template_name, language_code);",
            cancellationToken);

        // The earlier key would stop two shops from using the same template name.
        await using (var oldKeyCommand = connection.CreateCommand())
        {
            oldKeyCommand.CommandText = @"
SELECT COUNT(1) FROM information_schema.STATISTICS
WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'message_templates' AND INDEX_NAME = 'uq_message_templates';";

            if (Convert.ToInt32(await oldKeyCommand.ExecuteScalarAsync(cancellationToken)) > 0)
            {
                await using var dropCommand = connection.CreateCommand();
                dropCommand.CommandText = "ALTER TABLE message_templates DROP INDEX uq_message_templates;";
                await dropCommand.ExecuteNonQueryAsync(cancellationToken);
            }
        }

        await EnsureColumnExistsAsync(
            connection,
            "inbound_whatsapp_messages",
            "owner_user_id",
            "ALTER TABLE inbound_whatsapp_messages ADD COLUMN owner_user_id BIGINT NOT NULL DEFAULT 0;",
            cancellationToken);

        await EnsureIndexExistsAsync(
            connection,
            "outbound_messages",
            "ix_outbound_provider_message_id",
            "CREATE INDEX ix_outbound_provider_message_id ON outbound_messages(provider_message_id);",
            cancellationToken);

        await EnsureIndexExistsAsync(
            connection,
            "inbound_whatsapp_messages",
            "ix_inbound_provider_message_id",
            "CREATE INDEX ix_inbound_provider_message_id ON inbound_whatsapp_messages(provider_message_id);",
            cancellationToken);

        await EnsureIndexExistsAsync(
            connection,
            "inbound_whatsapp_messages",
            "ix_inbound_from_number",
            "CREATE INDEX ix_inbound_from_number ON inbound_whatsapp_messages(from_number);",
            cancellationToken);

        await EnsureIndexExistsAsync(
            connection,
            "inbound_whatsapp_messages",
            "ix_inbound_created_utc",
            "CREATE INDEX ix_inbound_created_utc ON inbound_whatsapp_messages(created_utc);",
            cancellationToken);

        await using (var normalizeApprovalCommand = connection.CreateCommand())
        {
            normalizeApprovalCommand.CommandText = @"
UPDATE app_users
SET approval_status = 'Approved'
WHERE approval_status IS NULL OR approval_status = '';";

            await normalizeApprovalCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await EnsureColumnExistsAsync(
            connection,
            "customers",
            "marketing_consent",
            "ALTER TABLE customers ADD COLUMN marketing_consent TINYINT(1) NOT NULL DEFAULT 0;",
            cancellationToken);

        await EnsureColumnExistsAsync(
            connection,
            "customers",
            "marketing_consent_utc",
            "ALTER TABLE customers ADD COLUMN marketing_consent_utc DATETIME NULL;",
            cancellationToken);

        await EnsureColumnExistsAsync(
            connection,
            "customers",
            "marketing_consent_source",
            "ALTER TABLE customers ADD COLUMN marketing_consent_source VARCHAR(80) NULL;",
            cancellationToken);

        await EnsureColumnExistsAsync(
            connection,
            "app_users",
            "monthly_message_limit",
            "ALTER TABLE app_users ADD COLUMN monthly_message_limit INT NULL;",
            cancellationToken);

        await EnsureColumnExistsAsync(
            connection,
            "outbound_messages",
            "template_id",
            "ALTER TABLE outbound_messages ADD COLUMN template_id BIGINT NULL;",
            cancellationToken);

        await EnsureColumnExistsAsync(
            connection,
            "outbound_messages",
            "template_params",
            "ALTER TABLE outbound_messages ADD COLUMN template_params TEXT NULL;",
            cancellationToken);

        await EnsureColumnExistsAsync(
            connection,
            "outbound_messages",
            "promotional",
            "ALTER TABLE outbound_messages ADD COLUMN promotional TINYINT(1) NULL;",
            cancellationToken);

        await EnsureColumnExistsAsync(
            connection,
            "outbound_messages",
            "subject",
            "ALTER TABLE outbound_messages ADD COLUMN subject VARCHAR(200) NULL;",
            cancellationToken);

        await EnsureColumnExistsAsync(
            connection,
            "outbound_messages",
            "source",
            "ALTER TABLE outbound_messages ADD COLUMN source VARCHAR(80) NULL;",
            cancellationToken);

        await EnsureColumnExistsAsync(
            connection,
            "outbound_messages",
            "resent_utc",
            "ALTER TABLE outbound_messages ADD COLUMN resent_utc DATETIME NULL;",
            cancellationToken);

        await EnsureColumnExistsAsync(
            connection,
            "shop_whatsapp_accounts",
            "provider",
            "ALTER TABLE shop_whatsapp_accounts ADD COLUMN provider VARCHAR(10) NOT NULL DEFAULT 'meta';",
            cancellationToken);

        await EnsureColumnExistsAsync(
            connection,
            "shop_whatsapp_accounts",
            "webhook_key",
            "ALTER TABLE shop_whatsapp_accounts ADD COLUMN webhook_key VARCHAR(40) NULL;",
            cancellationToken);

        await EnsureSuperAdminAsync(connection, cancellationToken);
    }

    private static async Task EnsureIndexExistsAsync(
        MySqlConnection connection,
        string tableName,
        string indexName,
        string createSql,
        CancellationToken cancellationToken)
    {
        const string existsSql = @"
SELECT COUNT(1)
FROM information_schema.STATISTICS
WHERE TABLE_SCHEMA = DATABASE()
  AND TABLE_NAME = @tableName
  AND INDEX_NAME = @indexName;";

        await using var existsCommand = connection.CreateCommand();
        existsCommand.CommandText = existsSql;
        existsCommand.Parameters.AddWithValue("@tableName", tableName);
        existsCommand.Parameters.AddWithValue("@indexName", indexName);

        var existsCount = Convert.ToInt32(await existsCommand.ExecuteScalarAsync(cancellationToken));
        if (existsCount > 0)
        {
            return;
        }

        await using var createCommand = connection.CreateCommand();
        createCommand.CommandText = createSql;
        await createCommand.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task EnsureColumnExistsAsync(
        MySqlConnection connection,
        string tableName,
        string columnName,
        string alterSql,
        CancellationToken cancellationToken)
    {
        const string existsSql = @"
SELECT COUNT(1)
FROM information_schema.COLUMNS
WHERE TABLE_SCHEMA = DATABASE()
  AND TABLE_NAME = @tableName
  AND COLUMN_NAME = @columnName;";

        await using var existsCommand = connection.CreateCommand();
        existsCommand.CommandText = existsSql;
        existsCommand.Parameters.AddWithValue("@tableName", tableName);
        existsCommand.Parameters.AddWithValue("@columnName", columnName);

        var existsCount = Convert.ToInt32(await existsCommand.ExecuteScalarAsync(cancellationToken));
        if (existsCount > 0)
        {
            return;
        }

        await using var alterCommand = connection.CreateCommand();
        alterCommand.CommandText = alterSql;
        await alterCommand.ExecuteNonQueryAsync(cancellationToken);
    }

    private async Task EnsureSuperAdminAsync(MySqlConnection connection, CancellationToken cancellationToken)
    {
        var email = NormalizeEmail(_superAdminSeedOptions.Email);
        if (string.IsNullOrWhiteSpace(email))
        {
            return;
        }

        const string checkSql = @"SELECT COUNT(1) FROM app_users WHERE LOWER(email) = LOWER(@email);";
        await using var checkCommand = connection.CreateCommand();
        checkCommand.CommandText = checkSql;
        checkCommand.Parameters.AddWithValue("@email", email);

        var count = Convert.ToInt32(await checkCommand.ExecuteScalarAsync(cancellationToken));
        if (count > 0)
        {
            return;
        }

        var password = string.IsNullOrWhiteSpace(_superAdminSeedOptions.Password)
            ? "ChangeMe@123"
            : _superAdminSeedOptions.Password;

        var fullName = string.IsNullOrWhiteSpace(_superAdminSeedOptions.FullName)
            ? "System Super Admin"
            : _superAdminSeedOptions.FullName.Trim();

        var passwordHash = _passwordHasher.Hash(password);

        const string insertSql = @"
INSERT INTO app_users (full_name, email, password_hash, role_name, is_active, approval_status, approved_utc)
VALUES (@fullName, @email, @passwordHash, @roleName, 1, 'Approved', UTC_TIMESTAMP());";

        await using var insertCommand = connection.CreateCommand();
        insertCommand.CommandText = insertSql;
        insertCommand.Parameters.AddWithValue("@fullName", fullName);
        insertCommand.Parameters.AddWithValue("@email", email);
        insertCommand.Parameters.AddWithValue("@passwordHash", passwordHash);
        insertCommand.Parameters.AddWithValue("@roleName", AppRoles.SuperAdmin);

        await insertCommand.ExecuteNonQueryAsync(cancellationToken);
    }

    private static string NormalizeEmail(string? email)
    {
        return string.IsNullOrWhiteSpace(email) ? string.Empty : email.Trim().ToLowerInvariant();
    }
}
