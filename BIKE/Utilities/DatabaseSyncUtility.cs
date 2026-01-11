using Microsoft.EntityFrameworkCore;
using BIKE.Data;
using System.Data;
using System.Text;

namespace BIKE.Utilities;

public class DatabaseSyncUtility
{
    private readonly ApplicationDbContext _context;
    private readonly ILogger<DatabaseSyncUtility> _logger;

    public DatabaseSyncUtility(ApplicationDbContext context, ILogger<DatabaseSyncUtility> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<Dictionary<string, object>> AnalyzeDatabaseStructure()
    {
        var result = new Dictionary<string, object>();
        
        try
        {
            var connection = _context.Database.GetDbConnection();
            await connection.OpenAsync();

            // Get all tables
            var tables = new List<Dictionary<string, object>>();
            var tableCommand = connection.CreateCommand();
            tableCommand.CommandText = @"
                SELECT TABLE_NAME 
                FROM INFORMATION_SCHEMA.TABLES 
                WHERE TABLE_TYPE = 'BASE TABLE' 
                AND TABLE_SCHEMA = 'dbo'
                ORDER BY TABLE_NAME";

            using (var reader = await tableCommand.ExecuteReaderAsync())
            {
                while (await reader.ReadAsync())
                {
                    var tableName = reader.GetString(0);
                    
                    // Get columns for this table
                    var columns = new List<Dictionary<string, object>>();
                    var columnCommand = connection.CreateCommand();
                    columnCommand.CommandText = $@"
                        SELECT 
                            COLUMN_NAME,
                            DATA_TYPE,
                            IS_NULLABLE,
                            CHARACTER_MAXIMUM_LENGTH,
                            COLUMN_DEFAULT,
                            ORDINAL_POSITION
                        FROM INFORMATION_SCHEMA.COLUMNS
                        WHERE TABLE_NAME = '{tableName}' AND TABLE_SCHEMA = 'dbo'
                        ORDER BY ORDINAL_POSITION";

                    using (var colReader = await columnCommand.ExecuteReaderAsync())
                    {
                        while (await colReader.ReadAsync())
                        {
                            columns.Add(new Dictionary<string, object>
                            {
                                ["Name"] = colReader.GetString(0),
                                ["DataType"] = colReader.GetString(1),
                                ["IsNullable"] = colReader.GetString(2),
                                ["MaxLength"] = colReader.IsDBNull(3) ? (object?)null : colReader.GetInt32(3),
                                ["Default"] = colReader.IsDBNull(4) ? (object?)null : colReader.GetString(4),
                                ["Position"] = colReader.GetInt32(5)
                            });
                        }
                    }

                    tables.Add(new Dictionary<string, object>
                    {
                        ["TableName"] = tableName,
                        ["Columns"] = columns
                    });
                }
            }

            await connection.CloseAsync();
            result["Tables"] = tables;
            result["Success"] = true;
        }
        catch (Exception ex)
        {
            result["Error"] = ex.Message;
            result["Success"] = false;
            _logger.LogError(ex, "Error analyzing database structure");
        }

        return result;
    }

    public string GenerateModelUpdates(Dictionary<string, object> dbStructure)
    {
        var sb = new StringBuilder();
        sb.AppendLine("// Các cập nhật cần thiết cho Models:");
        sb.AppendLine();

        if (dbStructure.ContainsKey("Tables"))
        {
            var tables = (List<Dictionary<string, object>>)dbStructure["Tables"];
            
            foreach (var table in tables)
            {
                var tableName = (string)table["TableName"];
                sb.AppendLine($"// Table: {tableName}");
                
                // Check if it matches expected naming
                var expectedModelName = GetExpectedModelName(tableName);
                if (expectedModelName != null)
                {
                    sb.AppendLine($"[Table(\"{tableName}\")]");
                    sb.AppendLine($"public partial class {expectedModelName}");
                    sb.AppendLine("{");
                    
                    var columns = (List<Dictionary<string, object>>)table["Columns"];
                    foreach (var col in columns)
                    {
                        var colName = (string)col["Name"];
                        var dataType = (string)col["DataType"];
                        var isNullable = (string)col["IsNullable"] == "YES";
                        
                        var csharpType = MapSqlTypeToCSharp(dataType, isNullable);
                        sb.AppendLine($"    public {csharpType} {colName} {{ get; set; }}");
                    }
                    
                    sb.AppendLine("}");
                    sb.AppendLine();
                }
            }
        }

        return sb.ToString();
    }

    private string? GetExpectedModelName(string tableName)
    {
        // Map table names to model names
        var mapping = new Dictionary<string, string>
        {
            ["tb_Account"] = "Account",
            ["tb_Role"] = "Role",
            ["tb_Customer"] = "Customer",
            ["tb_Category"] = "Category",
            ["tb_ProductCategory"] = "ProductCategory",
            ["tb_OrderStatus"] = "OrderStatus",
            ["tb_Product"] = "Product",
            ["tb_Order"] = "Order",
            ["tb_OrderDetail"] = "OrderDetail",
            ["tb_Payment"] = "Payment",
            ["tb_ProductReview"] = "ProductReview",
            ["tb_Blog"] = "Blog",
            ["tb_BlogComment"] = "BlogComment",
            ["tb_Contact"] = "Contact",
            ["tb_Menu"] = "Menu",
            // Without prefix
            ["Account"] = "Account",
            ["Role"] = "Role",
            ["Customer"] = "Customer",
            ["Category"] = "Category",
            ["ProductCategory"] = "ProductCategory",
            ["OrderStatus"] = "OrderStatus",
            ["Product"] = "Product",
            ["Order"] = "Order",
            ["OrderDetail"] = "OrderDetail",
            ["Payment"] = "Payment",
            ["ProductReview"] = "ProductReview",
            ["Blog"] = "Blog",
            ["BlogComment"] = "BlogComment",
            ["Contact"] = "Contact",
            ["Menu"] = "Menu"
        };

        return mapping.ContainsKey(tableName) ? mapping[tableName] : null;
    }

    private string MapSqlTypeToCSharp(string sqlType, bool isNullable)
    {
        var type = sqlType.ToLower() switch
        {
            "int" => "int",
            "bigint" => "long",
            "smallint" => "short",
            "tinyint" => "byte",
            "bit" => "bool",
            "decimal" or "numeric" or "money" => "decimal",
            "float" => "double",
            "real" => "float",
            "datetime" or "datetime2" or "smalldatetime" => "DateTime",
            "date" => "DateOnly",
            "time" => "TimeOnly",
            "char" or "varchar" or "nvarchar" or "text" or "ntext" => "string",
            "uniqueidentifier" => "Guid",
            "binary" or "varbinary" or "image" => "byte[]",
            _ => "object"
        };

        if (isNullable && type != "string" && type != "byte[]" && type != "object")
        {
            type += "?";
        }

        return type;
    }
}

