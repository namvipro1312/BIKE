using Microsoft.AspNetCore.Mvc;
using BIKE.Data;
using Microsoft.EntityFrameworkCore;

namespace BIKE.Controllers
{
    public class DiagnosticController : Controller
    {
        private readonly ApplicationDbContext _context;

        public DiagnosticController(ApplicationDbContext context)
        {
            _context = context;
        }

        // GET: Diagnostic/CheckProductBrand
        public async Task<IActionResult> CheckProductBrand()
        {
            var result = new Dictionary<string, object>();
            
            try
            {
                // Query để tìm các bảng có chứa từ "Brand"
                using var command = _context.Database.GetDbConnection().CreateCommand();
                command.CommandText = @"
                    SELECT TABLE_NAME 
                    FROM INFORMATION_SCHEMA.TABLES 
                    WHERE TABLE_TYPE = 'BASE TABLE' 
                    AND (TABLE_NAME LIKE '%Brand%' OR TABLE_NAME LIKE '%brand%')
                    ORDER BY TABLE_NAME";
                
                _context.Database.OpenConnection();
                
                var brandTables = new List<string>();
                using (var reader = await command.ExecuteReaderAsync())
                {
                    while (await reader.ReadAsync())
                    {
                        brandTables.Add(reader.GetString(0));
                    }
                }
                
                ViewBag.BrandTables = brandTables;
                result["BrandTables"] = brandTables;

                // Nếu tìm thấy bảng, lấy cấu trúc
                if (brandTables.Any())
                {
                    var firstTable = brandTables.First();
                    ViewBag.TableName = firstTable;
                    result["TableName"] = firstTable;
                    
                    command.CommandText = $@"
                        SELECT 
                            COLUMN_NAME,
                            DATA_TYPE,
                            CHARACTER_MAXIMUM_LENGTH,
                            IS_NULLABLE,
                            COLUMN_DEFAULT
                        FROM INFORMATION_SCHEMA.COLUMNS
                        WHERE TABLE_NAME = '{firstTable}'
                        ORDER BY ORDINAL_POSITION";
                    
                    var columns = new List<ColumnInfo>();
                    using (var reader = await command.ExecuteReaderAsync())
                    {
                        while (await reader.ReadAsync())
                        {
                            columns.Add(new ColumnInfo
                            {
                                ColumnName = reader.IsDBNull(0) ? "" : reader.GetString(0),
                                DataType = reader.IsDBNull(1) ? "" : reader.GetString(1),
                                MaxLength = reader.IsDBNull(2) ? null : reader.GetInt32(2),
                                IsNullable = reader.IsDBNull(3) ? "" : reader.GetString(3),
                                DefaultValue = reader.IsDBNull(4) ? null : reader.GetString(4)
                            });
                        }
                    }
                    
                    ViewBag.Columns = columns;
                    result["Columns"] = columns;
                }

                // Kiểm tra bảng Product có cột BrandID không
                command.CommandText = @"
                    SELECT 
                        COLUMN_NAME,
                        DATA_TYPE,
                        CHARACTER_MAXIMUM_LENGTH,
                        IS_NULLABLE
                    FROM INFORMATION_SCHEMA.COLUMNS
                    WHERE TABLE_NAME = 'tb_Product'
                    AND (COLUMN_NAME LIKE '%Brand%' OR COLUMN_NAME LIKE '%brand%')
                    ORDER BY ORDINAL_POSITION";
                
                var productBrandColumns = new List<ColumnInfo>();
                using (var reader = await command.ExecuteReaderAsync())
                {
                    while (await reader.ReadAsync())
                    {
                        productBrandColumns.Add(new ColumnInfo
                        {
                            ColumnName = reader.IsDBNull(0) ? "" : reader.GetString(0),
                            DataType = reader.IsDBNull(1) ? "" : reader.GetString(1),
                            MaxLength = reader.IsDBNull(2) ? null : reader.GetInt32(2),
                            IsNullable = reader.IsDBNull(3) ? "" : reader.GetString(3)
                        });
                    }
                }
                
                ViewBag.ProductBrandColumns = productBrandColumns;
                result["ProductBrandColumns"] = productBrandColumns;
                
                return View(result);
            }
            catch (Exception ex)
            {
                ViewBag.Error = ex.Message;
                result["Error"] = ex.Message;
                return View(result);
            }
            finally
            {
                _context.Database.CloseConnection();
            }
        }
    }

    // Helper class để map kết quả query
    public class ColumnInfo
    {
        public string ColumnName { get; set; } = string.Empty;
        public string DataType { get; set; } = string.Empty;
        public int? MaxLength { get; set; }
        public string IsNullable { get; set; } = string.Empty;
        public string? DefaultValue { get; set; }
    }
}

