using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using BIKE.Data;
using BIKE.Models;
using BIKE.Controllers;
using X.PagedList;
using X.PagedList.Mvc.Core;

namespace BIKE.Areas.Admin.Controllers
{
    // ViewModel cho Top Rented Products
    public class TopRentedProductViewModel
    {
        public int ProductID { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public string CategoryName { get; set; } = string.Empty;
        public int Count { get; set; }
    }

    [Area("Admin")]
    public class AdminController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly ILogger<AdminController> _logger;

        public AdminController(ApplicationDbContext context, ILogger<AdminController> logger)
        {
            _context = context;
            _logger = logger;
        }

        // Dashboard
        public async Task<IActionResult> Index()
        {
            // Get available status
            var availableStatus = await _context.OrderStatuses
                .FirstOrDefaultAsync(s => s.StatusName == "Có sẵn" || s.StatusName == "Available");
            
            // Get active orders
            var activeOrderStatus = await _context.OrderStatuses
                .FirstOrDefaultAsync(s => s.StatusName == "Đang thuê" || s.StatusName == "Renting");
            var activeOrders = activeOrderStatus != null
                ? await _context.Orders.CountAsync(o => o.OrderStatusID == activeOrderStatus.StatusID)
                : 0;
            
            // Get completed orders
            var completedOrderStatus = await _context.OrderStatuses
                .FirstOrDefaultAsync(s => s.StatusName == "Hoàn thành" || s.StatusName == "Completed");
            var completedOrders = completedOrderStatus != null
                ? await _context.Orders
                    .Where(o => o.OrderStatusID == completedOrderStatus.StatusID && o.TotalAmount > 0)
                    .ToListAsync()
                : new List<Order>();
            
            // Get pending orders
            var pendingOrderStatus = await _context.OrderStatuses
                .FirstOrDefaultAsync(s => s.StatusName == "Chờ xác nhận" || s.StatusName == "Pending");
            var pendingOrders = pendingOrderStatus != null
                ? await _context.Orders.CountAsync(o => o.OrderStatusID == pendingOrderStatus.StatusID)
                : 0;

            // Revenue by month (last 6 months)
            var sixMonthsAgo = DateTime.Now.AddMonths(-6);
            var monthlyRevenue = await _context.Orders
                .Where(o => completedOrderStatus != null && o.OrderStatusID == completedOrderStatus.StatusID 
                    && o.OrderDate >= sixMonthsAgo && o.TotalAmount > 0)
                .GroupBy(o => new { Year = o.OrderDate.Year, Month = o.OrderDate.Month })
                .Select(g => new { Month = g.Key.Month, Year = g.Key.Year, Revenue = g.Sum(o => o.TotalAmount) })
                .OrderBy(x => x.Year).ThenBy(x => x.Month)
                .ToListAsync();

            // Top rented products
            var topRentedProducts = await _context.OrderDetails
                .Include(od => od.Product)
                    .ThenInclude(p => p.ProductCategory)
                .GroupBy(od => new { od.ProductID, od.Product.ProductName, CategoryName = od.Product.ProductCategory != null ? od.Product.ProductCategory.CategoryName : "" })
                .Select(g => new TopRentedProductViewModel 
                { 
                    ProductID = g.Key.ProductID, 
                    ProductName = g.Key.ProductName, 
                    CategoryName = g.Key.CategoryName, 
                    Count = g.Count() 
                })
                .OrderByDescending(x => x.Count)
                .Take(5)
                .ToListAsync();

            // Recent orders
            var recentOrders = await _context.Orders
                .Include(o => o.Customer)
                .Include(o => o.OrderDetails)
                    .ThenInclude(od => od.Product)
                .OrderByDescending(o => o.OrderDate)
                .Take(10)
                .ToListAsync();

            var viewModel = new AdminDashboardViewModel
            {
                TotalMotorcycles = await _context.Products.CountAsync(),
                AvailableMotorcycles = availableStatus != null 
                    ? await _context.Products.CountAsync(p => p.Status == availableStatus.StatusName)
                    : 0,
                TotalRentals = await _context.Orders.CountAsync(),
                ActiveRentals = activeOrders,
                TotalCustomers = await _context.Customers.CountAsync(),
                TotalRevenue = completedOrders.Sum(o => o.TotalAmount ?? 0)
            };

            ViewBag.PendingRentals = pendingOrders;
            ViewBag.MonthlyRevenue = monthlyRevenue;
            ViewBag.TopRentedBikes = topRentedProducts;
            ViewBag.RecentRentals = recentOrders;
            
            // Calculate monthly revenue with null safety
            var thisMonthRev = monthlyRevenue?.Where(m => m.Year == DateTime.Now.Year && m.Month == DateTime.Now.Month).Sum(m => m.Revenue) ?? 0m;
            var lastMonthRev = monthlyRevenue?.Where(m => m.Year == DateTime.Now.AddMonths(-1).Year && m.Month == DateTime.Now.AddMonths(-1).Month).Sum(m => m.Revenue) ?? 0m;
            
            ViewBag.ThisMonthRevenue = thisMonthRev;
            ViewBag.LastMonthRevenue = lastMonthRev;

            return View(viewModel);
        }

        #region Product Management

        // GET: Admin/Products
        public async Task<IActionResult> Products(int? page, string searchString)
        {
            int pageSize = 10;
            int pageNumber = page ?? 1;

            var products = _context.Products
                .Include(p => p.ProductCategory)
                .Include(p => p.Brand)
                .AsQueryable();

            if (!string.IsNullOrEmpty(searchString))
            {
                products = products.Where(p =>
                    p.ProductName.Contains(searchString) ||
                    p.LicensePlate.Contains(searchString) ||
                    (p.ProductCategory != null && p.ProductCategory.CategoryName.Contains(searchString)));
            }

            products = products.OrderByDescending(p => p.ProductID);

            var allProducts = await products.ToListAsync();
            var pagedProducts = allProducts.Skip((pageNumber - 1) * pageSize).Take(pageSize).ToList();
            var pagedList = new StaticPagedList<Product>(pagedProducts, pageNumber, pageSize, allProducts.Count);
            return View(pagedList);
        }

        // GET: Admin/Products/Create
        public IActionResult CreateProduct()
        {
            ViewBag.Brands = new SelectList(_context.ProductBrands.Where(b => b.IsActive), "BrandID", "BrandName");
            ViewBag.ProductCategories = new SelectList(_context.ProductCategories.Where(pc => pc.IsActive), "ProductCategoryID", "CategoryName");
            return View();
        }

        // POST: Admin/Products/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateProduct(Product product)
        {
            if (ModelState.IsValid)
            {
                _context.Add(product);
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = "Đã thêm sản phẩm mới thành công.";
                return RedirectToAction(nameof(Products), new { page = 1 });
            }
            ViewBag.Brands = new SelectList(_context.ProductBrands.Where(b => b.IsActive), "BrandID", "BrandName", product.BrandID);
            ViewBag.ProductCategories = new SelectList(_context.ProductCategories.Where(pc => pc.IsActive), "ProductCategoryID", "CategoryName", product.ProductCategoryID);
            return View(product);
        }

        // GET: Admin/Products/Edit/5
        public async Task<IActionResult> EditProduct(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var product = await _context.Products.FindAsync(id);
            if (product == null)
            {
                return NotFound();
            }
            ViewBag.Brands = new SelectList(_context.ProductBrands.Where(b => b.IsActive), "BrandID", "BrandName", product.BrandID);
            ViewBag.ProductCategories = new SelectList(_context.ProductCategories.Where(pc => pc.IsActive), "ProductCategoryID", "CategoryName", product.ProductCategoryID);
            return View(product);
        }

        // POST: Admin/Products/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditProduct(int id, Product product)
        {
            if (id != product.ProductID)
            {
                return NotFound();
            }

            if (ModelState.IsValid)
            {
                try
                {
                    _context.Update(product);
                    await _context.SaveChangesAsync();
                    TempData["SuccessMessage"] = "Đã cập nhật sản phẩm thành công.";
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!ProductExists(product.ProductID))
                    {
                        return NotFound();
                    }
                    throw;
                }
                return RedirectToAction(nameof(Products));
            }
            ViewBag.Brands = new SelectList(_context.ProductBrands.Where(b => b.IsActive), "BrandID", "BrandName", product.BrandID);
            ViewBag.ProductCategories = new SelectList(_context.ProductCategories.Where(pc => pc.IsActive), "ProductCategoryID", "CategoryName", product.ProductCategoryID);
            return View(product);
        }

        // GET: Admin/Products/Delete/5
        public async Task<IActionResult> DeleteProduct(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var product = await _context.Products
                .Include(p => p.ProductCategory)
                .FirstOrDefaultAsync(p => p.ProductID == id);
            if (product == null)
            {
                return NotFound();
            }

            return View(product);
        }

        // POST: Admin/Products/Delete/5
        [HttpPost, ActionName("DeleteProduct")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteProductConfirmed(int id)
        {
            var product = await _context.Products.FindAsync(id);
            if (product != null)
            {
                _context.Products.Remove(product);
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = "Đã xóa sản phẩm thành công.";
            }

            return RedirectToAction(nameof(Products));
        }

        private bool ProductExists(int id)
        {
            return _context.Products.Any(e => e.ProductID == id);
        }

        #endregion

        #region Category Management

        // GET: Admin/Categories
        public async Task<IActionResult> Categories(int? page)
        {
            int pageSize = 10;
            int pageNumber = page ?? 1;
            var allCategories = await _context.Categories.OrderByDescending(c => c.CategoryID).ToListAsync();
            var categories = allCategories.Skip((pageNumber - 1) * pageSize).Take(pageSize).ToList();
            var pagedCategories = new StaticPagedList<Category>(categories, pageNumber, pageSize, allCategories.Count);
            return View(pagedCategories);
        }

        // GET: Admin/Categories/Create
        public IActionResult CreateCategory()
        {
            return View();
        }

        // POST: Admin/Categories/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateCategory(Category category)
        {
            if (ModelState.IsValid)
            {
                _context.Add(category);
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = "Đã thêm danh mục mới thành công.";
                return RedirectToAction(nameof(Categories), new { page = 1 });
            }
            return View(category);
        }

        // GET: Admin/Categories/Edit/5
        public async Task<IActionResult> EditCategory(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var category = await _context.Categories.FindAsync(id);
            if (category == null)
            {
                return NotFound();
            }
            return View(category);
        }

        // POST: Admin/Categories/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditCategory(int id, Category category)
        {
            if (id != category.CategoryID)
            {
                return NotFound();
            }

            if (ModelState.IsValid)
            {
                try
                {
                    _context.Update(category);
                    await _context.SaveChangesAsync();
                    TempData["SuccessMessage"] = "Đã cập nhật danh mục thành công.";
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!CategoryExists(category.CategoryID))
                    {
                        return NotFound();
                    }
                    throw;
                }
                return RedirectToAction(nameof(Categories));
            }
            return View(category);
        }

        // POST: Admin/Categories/Delete/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteCategory(int id)
        {
            try
            {
                var category = await _context.Categories.FindAsync(id);
                if (category != null)
                {
                    // Products không sử dụng Category (blog category) nữa, chỉ sử dụng ProductCategory
                    // Xóa Category
                    _context.Categories.Remove(category);
                    await _context.SaveChangesAsync();
                    TempData["SuccessMessage"] = "Đã xóa danh mục thành công.";
                }
            }
            catch (DbUpdateException ex)
            {
                _logger.LogError(ex, "Error deleting category with id {CategoryId}", id);
                TempData["ErrorMessage"] = "Không thể xóa danh mục này vì vẫn còn sản phẩm đang sử dụng.";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error deleting category with id {CategoryId}", id);
                TempData["ErrorMessage"] = "Đã xảy ra lỗi khi xóa danh mục.";
            }

            return RedirectToAction(nameof(Categories));
        }

        private bool CategoryExists(int id)
        {
            return _context.Categories.Any(e => e.CategoryID == id);
        }

        #endregion

        #region ProductCategory Management

        // GET: Admin/ProductCategories
        public async Task<IActionResult> ProductCategories(int? page)
        {
            int pageSize = 10;
            int pageNumber = page ?? 1;
            var allCategories = await _context.ProductCategories.OrderByDescending(pc => pc.ProductCategoryID).ToListAsync();
            var categories = allCategories.Skip((pageNumber - 1) * pageSize).Take(pageSize).ToList();
            var pagedCategories = new StaticPagedList<ProductCategory>(categories, pageNumber, pageSize, allCategories.Count);
            return View(pagedCategories);
        }

        // GET: Admin/ProductCategories/Create
        public IActionResult CreateProductCategory()
        {
            return View();
        }

        // POST: Admin/ProductCategories/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateProductCategory(ProductCategory productCategory)
        {
            if (ModelState.IsValid)
            {
                _context.Add(productCategory);
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = "Đã thêm loại sản phẩm mới thành công.";
                return RedirectToAction(nameof(ProductCategories), new { page = 1 });
            }
            return View(productCategory);
        }

        // GET: Admin/ProductCategories/Edit/5
        public async Task<IActionResult> EditProductCategory(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var productCategory = await _context.ProductCategories.FindAsync(id);
            if (productCategory == null)
            {
                return NotFound();
            }
            return View(productCategory);
        }

        // POST: Admin/ProductCategories/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditProductCategory(int id, ProductCategory productCategory)
        {
            if (id != productCategory.ProductCategoryID)
            {
                return NotFound();
            }

            if (ModelState.IsValid)
            {
                try
                {
                    _context.Update(productCategory);
                    await _context.SaveChangesAsync();
                    TempData["SuccessMessage"] = "Đã cập nhật loại sản phẩm thành công.";
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!ProductCategoryExists(productCategory.ProductCategoryID))
                    {
                        return NotFound();
                    }
                    throw;
                }
                return RedirectToAction(nameof(ProductCategories));
            }
            return View(productCategory);
        }

        // POST: Admin/ProductCategories/Delete/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteProductCategory(int id)
        {
            try
            {
                var productCategory = await _context.ProductCategories.FindAsync(id);
                if (productCategory != null)
                {
                    // Product không có ProductCategoryID trong database nên không cần kiểm tra

                    // Xóa ProductCategory sau khi đã xử lý các tham chiếu
                    _context.ProductCategories.Remove(productCategory);
                    await _context.SaveChangesAsync();
                    TempData["SuccessMessage"] = "Đã xóa loại sản phẩm thành công.";
                }
            }
            catch (DbUpdateException ex)
            {
                _logger.LogError(ex, "Error deleting product category with id {ProductCategoryId}", id);
                TempData["ErrorMessage"] = "Không thể xóa loại sản phẩm này vì vẫn còn sản phẩm đang sử dụng.";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error deleting product category with id {ProductCategoryId}", id);
                TempData["ErrorMessage"] = "Đã xảy ra lỗi khi xóa loại sản phẩm.";
            }

            return RedirectToAction(nameof(ProductCategories));
        }

        private bool ProductCategoryExists(int id)
        {
            return _context.ProductCategories.Any(e => e.ProductCategoryID == id);
        }

        #endregion

        #region Customer Management

        // GET: Admin/Customers
        public async Task<IActionResult> Customers(int? page, string searchString)
        {
            int pageSize = 10;
            int pageNumber = page ?? 1;

            var customers = _context.Customers
                .AsQueryable();

            if (!string.IsNullOrEmpty(searchString))
            {
                customers = customers.Where(c =>
                    c.FullName.Contains(searchString) ||
                    (c.Email != null && c.Email.Contains(searchString)) ||
                    (c.Phone != null && c.Phone.Contains(searchString)));
            }

            customers = customers.OrderByDescending(c => c.RegisterDate);

            var allCustomers = await customers.ToListAsync();
            var pagedCustomers = allCustomers.Skip((pageNumber - 1) * pageSize).Take(pageSize).ToList();
            var pagedList = new StaticPagedList<Customer>(pagedCustomers, pageNumber, pageSize, allCustomers.Count);
            return View(pagedList);
        }

        // GET: Admin/Customers/Edit/5
        public async Task<IActionResult> EditCustomer(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var customer = await _context.Customers
                .FirstOrDefaultAsync(c => c.CustomerID == id);
            if (customer == null)
            {
                return NotFound();
            }
            return View(customer);
        }

        // POST: Admin/Customers/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditCustomer(int id, Customer customer)
        {
            if (id != customer.CustomerID)
            {
                return NotFound();
            }

            if (ModelState.IsValid)
            {
                try
                {
                    _context.Update(customer);
                    await _context.SaveChangesAsync();
                    TempData["SuccessMessage"] = "Đã cập nhật khách hàng thành công.";
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!CustomerExists(customer.CustomerID))
                    {
                        return NotFound();
                    }
                    throw;
                }
                return RedirectToAction(nameof(Customers));
            }
            return View(customer);
        }

        // POST: Admin/Customers/Delete/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteCustomer(int id)
        {
            try
            {
                var customer = await _context.Customers
                    .Include(c => c.Orders)
                    .FirstOrDefaultAsync(c => c.CustomerID == id);
                
                if (customer != null)
                {
                    // Kiểm tra xem có đơn hàng nào không
                    if (customer.Orders != null && customer.Orders.Any())
                    {
                        TempData["ErrorMessage"] = "Không thể xóa khách hàng này vì vẫn còn đơn hàng liên quan.";
                        return RedirectToAction(nameof(Customers));
                    }

                    // Kiểm tra và xóa các review liên quan (nếu có)
                    var productReviews = await _context.ProductReviews
                        .Where(pr => pr.CustomerName == customer.FullName || (pr.Phone != null && pr.Phone == customer.Phone))
                        .ToListAsync();
                    
                    if (productReviews.Any())
                    {
                        _context.ProductReviews.RemoveRange(productReviews);
                        await _context.SaveChangesAsync();
                    }

                    // Xóa customer sau khi đã xử lý các tham chiếu
                    _context.Customers.Remove(customer);
                    await _context.SaveChangesAsync();
                    TempData["SuccessMessage"] = "Đã xóa khách hàng thành công.";
                }
            }
            catch (DbUpdateException ex)
            {
                _logger.LogError(ex, "Error deleting customer with id {CustomerId}", id);
                TempData["ErrorMessage"] = "Không thể xóa khách hàng này vì vẫn còn dữ liệu liên quan.";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error deleting customer with id {CustomerId}", id);
                TempData["ErrorMessage"] = "Đã xảy ra lỗi khi xóa khách hàng.";
            }

            return RedirectToAction(nameof(Customers));
        }

        private bool CustomerExists(int id)
        {
            return _context.Customers.Any(e => e.CustomerID == id);
        }

        #endregion

        #region Order Management

        // GET: Admin/Orders
        public async Task<IActionResult> Orders(int? page, string searchString)
        {
            int pageSize = 10;
            int pageNumber = page ?? 1;

            var orders = _context.Orders
                .Include(o => o.Customer)
                .Include(o => o.OrderDetails)
                    .ThenInclude(od => od.Product)
                .Include(o => o.OrderStatus)
                .Include(o => o.Payments)
                    .ThenInclude(p => p.PaymentMethod)
                .AsQueryable();

            if (!string.IsNullOrEmpty(searchString))
            {
                orders = orders.Where(o =>
                    (o.Customer != null && o.Customer.FullName.Contains(searchString)) ||
                    (o.Customer != null && o.Customer.Phone.Contains(searchString)) ||
                    o.CustomerName.Contains(searchString) ||
                    o.Phone.Contains(searchString) ||
                    o.OrderCode.Contains(searchString));
            }

            orders = orders.OrderByDescending(o => o.OrderDate);

            var allOrders = await orders.ToListAsync();
            var pagedOrders = allOrders.Skip((pageNumber - 1) * pageSize).Take(pageSize).ToList();
            var pagedList = new StaticPagedList<Order>(pagedOrders, pageNumber, pageSize, allOrders.Count);
            return View(pagedList);
        }

        // GET: Admin/Orders/Edit/5
        public async Task<IActionResult> EditOrder(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var order = await _context.Orders
                .Include(o => o.Customer)
                .Include(o => o.OrderDetails)
                    .ThenInclude(od => od.Product)
                .Include(o => o.OrderStatus)
                .FirstOrDefaultAsync(o => o.OrderID == id);
            if (order == null)
            {
                return NotFound();
            }
            // Chỉ lấy 5 trạng thái: Đã xác nhận, Đã trả xe, Đang thuê, Chờ duyệt, Đã hủy
            var allowedStatusNames = new[] { "Đã xác nhận", "Đã trả xe", "Đang thuê", "Chờ duyệt", "Đã hủy", "Hủy" };
            var allowedStatuses = await _context.OrderStatuses
                .Where(s => allowedStatusNames.Contains(s.StatusName))
                .ToListAsync();

            ViewBag.OrderStatuses = new SelectList(allowedStatuses, "StatusID", "StatusName", order.OrderStatusID);
            return View(order);
        }

        // POST: Admin/Orders/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditOrder(int id, Order order)
        {
            if (id != order.OrderID)
            {
                return NotFound();
            }

            // Load order từ database
            var existingOrder = await _context.Orders
                .Include(o => o.Customer)
                .Include(o => o.OrderDetails)
                .Include(o => o.OrderStatus)
                .FirstOrDefaultAsync(o => o.OrderID == id);

            if (existingOrder == null)
            {
                return NotFound();
            }

            // Set giá trị từ existingOrder vào order để tránh validation error
            // Sử dụng null-coalescing để set giá trị mặc định nếu null hoặc empty
            order.CustomerName = existingOrder.CustomerName ?? "N/A";
            order.Phone = existingOrder.Phone ?? "N/A";
            order.OrderCode = existingOrder.OrderCode ?? $"HD{existingOrder.OrderID}";
            order.CustomerID = existingOrder.CustomerID;
            order.OrderDate = existingOrder.OrderDate;

            // Bỏ qua validation cho các trường không được sửa
            ModelState.Remove("CustomerName");
            ModelState.Remove("Phone");
            ModelState.Remove("OrderCode");
            ModelState.Remove("CustomerID");
            ModelState.Remove("OrderDate");
            
            // Bỏ qua validation cho navigation properties (không được gửi từ form)
            ModelState.Remove("OrderStatus");
            ModelState.Remove("Customer");
            ModelState.Remove("OrderDetails");
            ModelState.Remove("Payments");

            if (ModelState.IsValid)
            {
                try
                {
                    // Chỉ cập nhật các trường được phép sửa
                    existingOrder.RentDate = order.RentDate;
                    existingOrder.ReturnDate = order.ReturnDate;
                    existingOrder.OrderStatusID = order.OrderStatusID;
                    existingOrder.Note = order.Note;
                    
                    // Recalculate total from order details
                    var orderDetails = await _context.OrderDetails
                        .Where(od => od.OrderID == existingOrder.OrderID)
                        .ToListAsync();
                    existingOrder.TotalAmount = orderDetails.Sum(od => od.UnitPrice * od.Days);
                    
                    existingOrder.ModifiedDate = DateTime.Now;
                    
                    _context.Update(existingOrder);
                    await _context.SaveChangesAsync();
                    TempData["SuccessMessage"] = "Đã cập nhật đơn hàng thành công.";
                    return RedirectToAction(nameof(Orders));
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!OrderExists(order.OrderID))
                    {
                        return NotFound();
                    }
                    throw;
                }
                catch (Exception ex)
                {
                    _logger?.LogError(ex, "Error updating order {OrderID}", order.OrderID);
                    TempData["ErrorMessage"] = "Có lỗi xảy ra khi cập nhật đơn hàng: " + ex.Message;
                }
            }
            
            // Chỉ lấy 5 trạng thái: Đã xác nhận, Đã trả xe, Đang thuê, Chờ duyệt, Đã hủy
            var allowedStatusNames = new[] { "Đã xác nhận", "Đã trả xe", "Đang thuê", "Chờ duyệt", "Đã hủy", "Hủy" };
            var allowedStatuses = await _context.OrderStatuses
                .Where(s => allowedStatusNames.Contains(s.StatusName))
                .ToListAsync();

            ViewBag.OrderStatuses = new SelectList(allowedStatuses, "StatusID", "StatusName", order.OrderStatusID);
            
            // Load lại order để hiển thị
            existingOrder = await _context.Orders
                .Include(o => o.Customer)
                .Include(o => o.OrderDetails)
                    .ThenInclude(od => od.Product)
                .Include(o => o.OrderStatus)
                .FirstOrDefaultAsync(o => o.OrderID == id);
            
            return View(existingOrder);
        }

        // POST: Admin/Orders/Complete/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CompleteOrder(int id)
        {
            var order = await _context.Orders
                .Include(o => o.OrderDetails)
                    .ThenInclude(od => od.Product)
                .FirstOrDefaultAsync(o => o.OrderID == id);
            if (order != null)
            {
                // Update order status to completed
                var completedStatus = await _context.OrderStatuses
                    .FirstOrDefaultAsync(s => s.StatusName == "Hoàn thành" || s.StatusName == "Completed");
                if (completedStatus != null)
                {
                    order.OrderStatusID = completedStatus.StatusID;
                }
                order.ActualReturnDate = DateTime.Now;
                
                // Update product status to available
                foreach (var detail in order.OrderDetails)
                {
                    if (detail.Product != null)
                    {
                        detail.Product.Status = "Sẵn sàng";
                        _context.Update(detail.Product);
                    }
                }
                
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = "Đã hoàn thành đơn hàng thành công.";
            }
            return RedirectToAction(nameof(Orders));
        }

        // POST: Admin/Orders/Cancel/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CancelOrder(int id)
        {
            var order = await _context.Orders
                .Include(o => o.OrderDetails)
                    .ThenInclude(od => od.Product)
                .Include(o => o.Payments)
                    .ThenInclude(p => p.PaymentMethod)
                .FirstOrDefaultAsync(o => o.OrderID == id);
            
            if (order == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy đơn hàng.";
                return RedirectToAction(nameof(Orders));
            }

            // Check if order is already cancelled
            var cancelledStatusNames = new[] { "Hủy", "Cancel", "Cancelled" };
            if (order.OrderStatus != null && cancelledStatusNames.Contains(order.OrderStatus.StatusName))
            {
                TempData["ErrorMessage"] = "Đơn hàng này đã bị hủy rồi.";
                return RedirectToAction(nameof(Orders));
            }

            // Get or create cancelled status
            var cancelledStatus = await _context.OrderStatuses
                .FirstOrDefaultAsync(s => s.StatusName == "Hủy" || s.StatusName == "Cancel" || s.StatusName == "Cancelled");
            
            if (cancelledStatus == null)
            {
                cancelledStatus = new OrderStatus
                {
                    StatusName = "Hủy",
                    Description = "Đơn hàng đã bị hủy"
                };
                _context.OrderStatuses.Add(cancelledStatus);
                await _context.SaveChangesAsync();
            }

            // Update order status to cancelled
            order.OrderStatusID = cancelledStatus.StatusID;
            order.ModifiedDate = DateTime.Now;
            order.Note = (order.Note ?? "") + $" [Hủy bởi Admin: {DateTime.Now.ToString("dd/MM/yyyy HH:mm")}]";
            _context.Update(order);

            // Mark payments as cancelled/refunded if exists
            if (order.Payments != null && order.Payments.Any())
            {
                foreach (var payment in order.Payments.Where(p => p.Status == true))
                {
                    payment.Status = false; // Mark as cancelled/refunded
                    payment.Note = (payment.Note ?? "") + $" [Đã hủy/hoàn tiền bởi Admin - {DateTime.Now.ToString("dd/MM/yyyy HH:mm")}]";
                    _context.Update(payment);
                }
            }

            // Revert product status to available
            foreach (var detail in order.OrderDetails)
            {
                if (detail.Product != null)
                {
                    detail.Product.Status = "Sẵn sàng";
                    _context.Update(detail.Product);
                }
            }

            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Đã hủy đơn hàng thành công.";
            
            return RedirectToAction(nameof(Orders));
        }

        private bool OrderExists(int id)
        {
            return _context.Orders.Any(e => e.OrderID == id);
        }

        #endregion

        #region Review Management

        // GET: Admin/Reviews
        public async Task<IActionResult> Reviews(int? page, string? statusFilter)
        {
            int pageSize = 10;
            int pageNumber = page ?? 1;

            var reviews = _context.ProductReviews
                .Include(r => r.Product)
                .AsQueryable();

            if (!string.IsNullOrEmpty(statusFilter))
            {
                if (statusFilter == "Approved")
                {
                    reviews = reviews.Where(r => r.IsApproved == true);
                }
                else if (statusFilter == "Pending")
                {
                    reviews = reviews.Where(r => r.IsApproved == false);
                }
            }

            reviews = reviews.OrderByDescending(r => r.ReviewDate);

            var allReviews = await reviews.ToListAsync();
            var pagedReviews = allReviews.Skip((pageNumber - 1) * pageSize).Take(pageSize).ToList();
            var pagedList = new StaticPagedList<ProductReview>(pagedReviews, pageNumber, pageSize, allReviews.Count);
            
            ViewBag.StatusFilter = statusFilter;
            return View(pagedList);
        }

        // POST: Admin/Reviews/Approve/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ApproveReview(int id)
        {
            var review = await _context.ProductReviews.FindAsync(id);
            if (review != null)
            {
                review.IsApproved = true;
                _context.Update(review);
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = "Đã duyệt đánh giá thành công.";
            }
            return RedirectToAction(nameof(Reviews));
        }

        // POST: Admin/Reviews/Reject/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RejectReview(int id)
        {
            var review = await _context.ProductReviews.FindAsync(id);
            if (review != null)
            {
                review.IsApproved = false;
                _context.Update(review);
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = "Đã từ chối đánh giá.";
            }
            return RedirectToAction(nameof(Reviews));
        }

        // POST: Admin/Reviews/ToggleStatus/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleReviewStatus(int id)
        {
            var review = await _context.ProductReviews.FindAsync(id);
            if (review != null)
            {
                review.IsApproved = !review.IsApproved;
                _context.Update(review);
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = review.IsApproved 
                    ? "Đã bật hiển thị đánh giá thành công." 
                    : "Đã tắt hiển thị đánh giá thành công.";
            }
            return RedirectToAction(nameof(Reviews));
        }

        // POST: Admin/Reviews/Delete/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteReview(int id)
        {
            var review = await _context.ProductReviews.FindAsync(id);
            if (review != null)
            {
                _context.ProductReviews.Remove(review);
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = "Đã xóa đánh giá thành công.";
            }
            return RedirectToAction(nameof(Reviews));
        }

        #endregion

        #region Blog Comment Management

        // GET: Admin/BlogComments
        public async Task<IActionResult> BlogComments(int? page, string? statusFilter)
        {
            int pageSize = 10;
            int pageNumber = page ?? 1;

            var comments = _context.BlogComments
                .Include(c => c.Blog)
                .AsQueryable();

            if (!string.IsNullOrEmpty(statusFilter))
            {
                if (statusFilter == "Approved")
                {
                    comments = comments.Where(c => c.IsApproved == true);
                }
                else if (statusFilter == "Pending")
                {
                    comments = comments.Where(c => c.IsApproved == false);
                }
            }

            comments = comments.OrderByDescending(c => c.CommentDate);

            var allComments = await comments.ToListAsync();
            var pagedComments = allComments.Skip((pageNumber - 1) * pageSize).Take(pageSize).ToList();
            var pagedList = new StaticPagedList<BlogComment>(pagedComments, pageNumber, pageSize, allComments.Count);
            
            ViewBag.StatusFilter = statusFilter;
            return View(pagedList);
        }

        // POST: Admin/BlogComments/Approve/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ApproveBlogComment(int id)
        {
            var comment = await _context.BlogComments.FindAsync(id);
            if (comment != null)
            {
                comment.IsApproved = true;
                _context.Update(comment);
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = "Đã duyệt bình luận thành công.";
            }
            return RedirectToAction(nameof(BlogComments));
        }

        // POST: Admin/BlogComments/Reject/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RejectBlogComment(int id)
        {
            var comment = await _context.BlogComments.FindAsync(id);
            if (comment != null)
            {
                comment.IsApproved = false;
                _context.Update(comment);
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = "Đã từ chối bình luận.";
            }
            return RedirectToAction(nameof(BlogComments));
        }

        // POST: Admin/BlogComments/ToggleStatus/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleBlogCommentStatus(int id)
        {
            var comment = await _context.BlogComments.FindAsync(id);
            if (comment != null)
            {
                comment.IsApproved = !comment.IsApproved;
                _context.Update(comment);
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = comment.IsApproved 
                    ? "Đã bật hiển thị bình luận thành công." 
                    : "Đã tắt hiển thị bình luận thành công.";
            }
            return RedirectToAction(nameof(BlogComments));
        }

        // POST: Admin/BlogComments/Delete/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteBlogComment(int id)
        {
            var comment = await _context.BlogComments.FindAsync(id);
            if (comment != null)
            {
                _context.BlogComments.Remove(comment);
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = "Đã xóa bình luận thành công.";
            }
            return RedirectToAction(nameof(BlogComments));
        }

        #endregion

        #region Account Management

        // GET: Admin/Accounts
        public async Task<IActionResult> Accounts(int? page, string searchString, string? roleFilter, string? statusFilter)
        {
            int pageSize = 10;
            int pageNumber = page ?? 1;

            var accounts = _context.Accounts
                .Include(a => a.Role)
                .AsQueryable();

            if (!string.IsNullOrEmpty(searchString))
            {
                accounts = accounts.Where(a =>
                    a.Username.Contains(searchString) ||
                    (a.FullName != null && a.FullName.Contains(searchString)) ||
                    (a.Email != null && a.Email.Contains(searchString)) ||
                    (a.Phone != null && a.Phone.Contains(searchString)));
            }

            if (!string.IsNullOrEmpty(roleFilter))
            {
                accounts = accounts.Where(a => a.Role != null && a.Role.RoleName == roleFilter);
            }

            if (!string.IsNullOrEmpty(statusFilter))
            {
                if (statusFilter == "Active")
                {
                    accounts = accounts.Where(a => a.IsActive == true);
                }
                else if (statusFilter == "Inactive")
                {
                    accounts = accounts.Where(a => a.IsActive == false);
                }
            }

            accounts = accounts.OrderByDescending(a => a.AccountID);

            var allAccounts = await accounts.ToListAsync();
            var pagedAccounts = allAccounts.Skip((pageNumber - 1) * pageSize).Take(pageSize).ToList();
            var pagedList = new StaticPagedList<Account>(pagedAccounts, pageNumber, pageSize, allAccounts.Count);

            ViewBag.SearchString = searchString;
            ViewBag.RoleFilter = roleFilter;
            ViewBag.StatusFilter = statusFilter;
            ViewBag.Roles = await _context.Roles.Select(r => r.RoleName).Distinct().ToListAsync();

            return View(pagedList);
        }

        // GET: Admin/Accounts/Edit/5
        public async Task<IActionResult> EditAccount(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var account = await _context.Accounts
                .Include(a => a.Role)
                .FirstOrDefaultAsync(a => a.AccountID == id);
            
            if (account == null)
            {
                return NotFound();
            }

            ViewBag.Roles = new SelectList(_context.Roles, "RoleID", "RoleName", account.RoleID);
            return View(account);
        }

        // POST: Admin/Accounts/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditAccount(int id, Account account)
        {
            if (id != account.AccountID)
            {
                return NotFound();
            }

            if (ModelState.IsValid)
            {
                try
                {
                    // Don't update password hash unless explicitly changed
                    var existingAccount = await _context.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.AccountID == id);
                    if (existingAccount != null)
                    {
                        account.PasswordHash = existingAccount.PasswordHash;
                    }

                    _context.Update(account);
                    await _context.SaveChangesAsync();
                    TempData["SuccessMessage"] = "Đã cập nhật tài khoản thành công.";
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!AccountExists(account.AccountID))
                    {
                        return NotFound();
                    }
                    throw;
                }
                return RedirectToAction(nameof(Accounts));
            }
            ViewBag.Roles = new SelectList(_context.Roles, "RoleID", "RoleName", account.RoleID);
            return View(account);
        }

        // POST: Admin/Accounts/ToggleStatus/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleAccountStatus(int id)
        {
            var account = await _context.Accounts.FindAsync(id);
            if (account == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy tài khoản.";
                return RedirectToAction(nameof(Accounts));
            }

            account.IsActive = !account.IsActive;
            _context.Update(account);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = account.IsActive 
                ? "Đã kích hoạt tài khoản thành công." 
                : "Đã vô hiệu hóa tài khoản thành công.";

            return RedirectToAction(nameof(Accounts));
        }

        private bool AccountExists(int id)
        {
            return _context.Accounts.Any(e => e.AccountID == id);
        }

        #endregion

    }
}

namespace BIKE.Controllers
{
    public class AdminDashboardViewModel
    {
        public int TotalMotorcycles { get; set; }
        public int AvailableMotorcycles { get; set; }
        public int TotalRentals { get; set; }
        public int ActiveRentals { get; set; }
        public int TotalCustomers { get; set; }
        public decimal TotalRevenue { get; set; }
    }
}
