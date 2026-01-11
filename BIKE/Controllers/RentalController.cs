using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using BIKE.Data;
using BIKE.Models;
using BIKE.Models.ViewModels;
using X.PagedList;
using X.PagedList.Mvc.Core;

namespace BIKE.Controllers;

[Authorize]
public class RentalController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly ILogger<RentalController> _logger;

    public RentalController(ApplicationDbContext context, ILogger<RentalController> logger)
    {
        _context = context;
        _logger = logger;
    }

    // GET: Rental/Book/{productId}
    [HttpGet]
    public async Task<IActionResult> Book(int productId)
    {
        var product = await _context.Products
            .FirstOrDefaultAsync(m => m.ProductID == productId);
        
        if (product != null)
        {
            await LoadBrandNamesAsync(new List<Product> { product });
        }

        if (product == null)
        {
            TempData["ErrorMessage"] = "Không tìm thấy xe máy này.";
            return RedirectToAction("Cars", "Home");
        }

        // Check if the product is available
        if (product.Status != "Sẵn sàng" && product.Status != "Available" && product.Status != "SanSang" && product.Status != "Có sẵn")
        {
            TempData["ErrorMessage"] = "Xe máy này hiện không có sẵn để thuê.";
            return RedirectToAction("Detail", "Home", new { id = productId });
        }

        ViewBag.Product = product;
        return View(new BookRentalViewModel 
        { 
            BikeId = productId, 
            RentDate = DateTime.Today, 
            ReturnDate = DateTime.Today.AddDays(1) 
        });
    }

    // POST: Rental/Book
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Book(BookRentalViewModel model)
    {
        _logger.LogInformation("Book POST called: BikeId={BikeId}, RentDate={RentDate}, ReturnDate={ReturnDate}", 
            model.BikeId, model.RentDate, model.ReturnDate);
        
        // Get CustomerID from claims
        var customerIdClaim = User.FindFirstValue("CustomerID");
        if (string.IsNullOrEmpty(customerIdClaim) || !int.TryParse(customerIdClaim, out int customerId))
        {
            _logger.LogWarning("User not authenticated or CustomerID not found");
            TempData["ErrorMessage"] = "Vui lòng đăng nhập để đặt xe.";
            return RedirectToAction("Index", "Home");
        }
        
        _logger.LogInformation("CustomerID={CustomerId}", customerId);
        
        // Load product for view
        var product = await _context.Products
            .Include(m => m.ProductCategory)
            .Include(m => m.Brand)
            .FirstOrDefaultAsync(m => m.ProductID == model.BikeId);

        if (product == null)
        {
            _logger.LogWarning("Product not found: BikeId={BikeId}", model.BikeId);
            TempData["ErrorMessage"] = "Không tìm thấy xe máy để đặt.";
            return RedirectToAction("Cars", "Home");
        }
        
        _logger.LogInformation("Processing booking for Product: {ProductName}, BikeId={BikeId}, Status={Status}", 
            product.ProductName, model.BikeId, product.Status);

        ViewBag.Product = product;

        // Log model values for debugging
        _logger.LogInformation("Model values: BikeId={BikeId}, RentDate={RentDate}, ReturnDate={ReturnDate}, Notes={Notes}", 
            model.BikeId, model.RentDate, model.ReturnDate, model.Notes ?? "null");

        if (!ModelState.IsValid)
        {
            var errors = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).ToList();
            _logger.LogWarning("ModelState is invalid. Errors: {Errors}", string.Join(", ", errors));
            
            // Log each field's state
            foreach (var key in ModelState.Keys)
            {
                var state = ModelState[key];
                if (state.Errors.Any())
                {
                    _logger.LogWarning("Field {Key} has errors: {Errors}", key, string.Join(", ", state.Errors.Select(e => e.ErrorMessage)));
                }
            }
            
            return View(model);
        }

        _logger.LogInformation("ModelState is valid, proceeding with date validation");

        // Validate dates
        if (model.RentDate < DateTime.Today)
        {
            _logger.LogWarning("RentDate is in the past: RentDate={RentDate}, Today={Today}", model.RentDate, DateTime.Today);
            ModelState.AddModelError("RentDate", "Ngày nhận xe không thể ở trong quá khứ.");
            return View(model);
        }

        // Don't allow booking too far in the future (max 6 months)
        var maxRentDate = DateTime.Today.AddMonths(6);
        if (model.RentDate > maxRentDate)
        {
            _logger.LogWarning("RentDate is too far in future: RentDate={RentDate}, MaxDate={MaxDate}", model.RentDate, maxRentDate);
            ModelState.AddModelError("RentDate", "Không thể đặt xe quá 6 tháng trong tương lai.");
            return View(model);
        }

        if (model.ReturnDate <= model.RentDate)
        {
            _logger.LogWarning("ReturnDate is not after RentDate: RentDate={RentDate}, ReturnDate={ReturnDate}", model.RentDate, model.ReturnDate);
            ModelState.AddModelError("ReturnDate", "Ngày trả xe phải sau ngày nhận xe.");
            return View(model);
        }

        // Don't allow rental period too long (max 30 days)
        var rentalDays = (model.ReturnDate - model.RentDate).Days + 1;
        if (rentalDays > 30)
        {
            _logger.LogWarning("Rental period too long: {RentalDays} days", rentalDays);
            ModelState.AddModelError("ReturnDate", "Thời gian thuê không được vượt quá 30 ngày. Vui lòng liên hệ để đặt thuê dài hạn.");
            return View(model);
        }

        _logger.LogInformation("Date validation passed: RentalDays={RentalDays}", rentalDays);

        // Check if product is still available - reload from database to get latest status
        var freshProduct = await _context.Products
            .FirstOrDefaultAsync(p => p.ProductID == model.BikeId);
        
        if (freshProduct == null)
        {
            _logger.LogWarning("Product not found in database: ProductID={ProductId}", model.BikeId);
            TempData["ErrorMessage"] = "Không tìm thấy xe máy này.";
            return RedirectToAction("Cars", "Home");
        }
        
        _logger.LogInformation("Checking product status: ProductID={ProductId}, Status={Status}", freshProduct.ProductID, freshProduct.Status);
        if (freshProduct.Status != "Sẵn sàng" && freshProduct.Status != "Available" && freshProduct.Status != "SanSang" && freshProduct.Status != "Có sẵn")
        {
            _logger.LogWarning("Product not available: ProductID={ProductId}, Status={Status}. REDIRECTING TO DETAIL PAGE", freshProduct.ProductID, freshProduct.Status);
            TempData["ErrorMessage"] = $"Xe máy này hiện không có sẵn để thuê. Trạng thái: {freshProduct.Status}";
            return RedirectToAction("Detail", "Home", new { id = model.BikeId });
        }
        
        _logger.LogInformation("Product is available. Status check passed.");
        
        // Update product reference to use fresh data
        product = freshProduct;
        var productToRent = freshProduct;

        // Check for overlapping rentals - simplified check since OrderDetail doesn't have dates
        _logger.LogInformation("Checking for overlapping orders: ProductID={ProductId}, RentDate={RentDate}, ReturnDate={ReturnDate}", 
            model.BikeId, model.RentDate, model.ReturnDate);
        
        try
        {
            // Get all orders for this product with their statuses
            var allOrdersForProduct = await _context.OrderDetails
                .Include(od => od.Order)
                    .ThenInclude(o => o.OrderStatus)
                .Where(od => od.ProductID == model.BikeId)
                .Select(od => od.Order)
                .Distinct()
                .ToListAsync();

            _logger.LogInformation("Found {Count} total orders for ProductID={ProductId}", allOrdersForProduct.Count, model.BikeId);

            // Log all orders and their statuses for debugging
            foreach (var existingOrder in allOrdersForProduct)
            {
                var statusName = existingOrder.OrderStatus?.StatusName ?? "NULL";
                var statusId = existingOrder.OrderStatusID;
                _logger.LogInformation("OrderID={OrderId}, OrderStatusID={StatusId}, StatusName='{StatusName}', RentDate={RentDate}, ReturnDate={ReturnDate}", 
                    existingOrder.OrderID, statusId, statusName, existingOrder.RentDate, existingOrder.ReturnDate);
            }

            // Filter out cancelled, returned, and completed orders
            // Use Trim() and case-insensitive comparison to handle any whitespace or case issues
            var cancelledStatusNames = new[] { "Hủy", "Cancel", "Cancelled", "Đã trả", "Hoàn thành" };
            
            var activeOrders = allOrdersForProduct
                .Where(o => 
                {
                    if (o.OrderStatus == null)
                    {
                        _logger.LogWarning("OrderID={OrderId} has NULL OrderStatus", o.OrderID);
                        return false; // Skip orders with null status
                    }
                    
                    var statusName = o.OrderStatus.StatusName?.Trim() ?? "";
                    var isCancelled = cancelledStatusNames.Any(cancelled => 
                        string.Equals(statusName, cancelled.Trim(), StringComparison.OrdinalIgnoreCase));
                    
                    if (isCancelled)
                    {
                        _logger.LogInformation("Filtering out OrderID={OrderId} with status '{StatusName}' (cancelled/returned)", o.OrderID, statusName);
                    }
                    
                    return !isCancelled;
                })
                .ToList();

            _logger.LogInformation("Found {Count} active (non-cancelled) orders for ProductID={ProductId}. Statuses: {Statuses}", 
                activeOrders.Count, model.BikeId, string.Join(", ", activeOrders.Select(o => o.OrderStatus?.StatusName ?? "NULL")));

            // Check for date overlap with active orders
            var overlappingOrders = activeOrders
                .Where(o => o.RentDate <= model.ReturnDate && o.ReturnDate >= model.RentDate)
                .ToList();

            if (overlappingOrders != null && overlappingOrders.Any())
            {
                var orderIds = overlappingOrders.Select(o => o.OrderID).Distinct().ToList();
                var orderStatuses = overlappingOrders.Select(o => o.OrderStatus?.StatusName ?? "NULL").Distinct().ToList();
                var orderDates = overlappingOrders.Select(o => $"{o.RentDate:dd/MM/yyyy}-{o.ReturnDate:dd/MM/yyyy}").ToList();
                
                _logger.LogWarning("Overlapping orders found for ProductID={ProductId}, RentDate={RentDate}, ReturnDate={ReturnDate}. OrderIDs={OrderIds}, Statuses={Statuses}, Dates={Dates}", 
                    model.BikeId, model.RentDate, model.ReturnDate, string.Join(",", orderIds), string.Join(",", orderStatuses), string.Join("; ", orderDates));
                
                // Show error on Book page instead of redirecting to Detail
                ModelState.AddModelError("", "Xe máy này đã được đặt trong khoảng thời gian bạn chọn. Vui lòng chọn khoảng thời gian khác.");
                return View(model);
            }
            
            _logger.LogInformation("No overlapping orders found. Overlap check passed.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error checking overlapping orders for ProductID={ProductId}. Exception: {ExceptionMessage}", model.BikeId, ex.Message);
            // Continue with booking if we can't check overlaps - better to allow booking than block it
            _logger.LogWarning("Continuing with booking despite overlap check error");
        }
        
        _logger.LogInformation("No overlapping orders found. Overlap check passed.");

        // Recalculate rental days (already validated above)
        rentalDays = (model.ReturnDate - model.RentDate).Days + 1;
        var totalAmount = (productToRent.PricePerDay ?? 0) * rentalDays;

        // Get status IDs - try multiple status names
        var pendingStatus = await _context.OrderStatuses
            .FirstOrDefaultAsync(s => s.StatusName == "Chờ duyệt" || s.StatusName == "Pending" || s.StatusName == "Chờ xác nhận");
        
        if (pendingStatus == null)
        {
            _logger.LogError("OrderStatus 'Chờ duyệt' not found in database. Available statuses:");
            var allStatuses = await _context.OrderStatuses.Select(s => s.StatusName).ToListAsync();
            _logger.LogError("Available OrderStatuses: {Statuses}", string.Join(", ", allStatuses));
            
            // Try to create default status if it doesn't exist
            pendingStatus = new OrderStatus
            {
                StatusName = "Chờ duyệt",
                Description = "Đơn hàng đang chờ được duyệt"
            };
            _context.OrderStatuses.Add(pendingStatus);
            await _context.SaveChangesAsync();
            _logger.LogInformation("Created default OrderStatus 'Chờ duyệt' with ID={StatusId}", pendingStatus.StatusID);
        }
        
        _logger.LogInformation("OrderStatus found: StatusID={StatusId}, StatusName={StatusName}", pendingStatus.StatusID, pendingStatus.StatusName);
        
        _logger.LogInformation("Using OrderStatus: StatusID={StatusId}, StatusName={StatusName}", pendingStatus.StatusID, pendingStatus.StatusName);

        // Get customer info
        var customer = await _context.Customers.FindAsync(customerId);
        if (customer == null)
        {
            TempData["ErrorMessage"] = "Không tìm thấy thông tin khách hàng.";
            return RedirectToAction("Index", "Home");
        }

        // Generate order code
        var orderCode = "HD" + DateTime.Now.ToString("yyyyMMdd") + new Random().Next(1000, 9999).ToString();

        var order = new Order
        {
            OrderCode = orderCode,
            CustomerID = customerId,
            CustomerName = customer.FullName,
            Phone = customer.Phone,
            Address = customer.Address,
            OrderDate = DateTime.Now,
            RentDate = model.RentDate,
            ReturnDate = model.ReturnDate,
            TotalAmount = totalAmount,
            DepositAmount = productToRent.Deposit ?? 0,
            OrderStatusID = pendingStatus.StatusID,
            Quantity = 1,
            PaymentStatus = 0, // 0 = Chưa thanh toán
            Note = model.Notes
        };

        try
        {
            _logger.LogInformation("Starting to create Order: BikeId={BikeId}, CustomerId={CustomerId}, RentDate={RentDate}, ReturnDate={ReturnDate}", 
                model.BikeId, customerId, model.RentDate, model.ReturnDate);
            
            _context.Add(order);
            await _context.SaveChangesAsync();
            
            _logger.LogInformation("Order saved to database: OrderID={OrderId}, OrderCode={OrderCode}", order.OrderID, orderCode);

            var orderDetail = new OrderDetail
            {
                OrderID = order.OrderID,
                ProductID = model.BikeId,
                UnitPrice = productToRent.PricePerDay,
                Quantity = rentalDays
            };
            _context.Add(orderDetail);

            // Update product status to "Chờ duyệt"
            productToRent.Status = "Chờ duyệt";
            _context.Update(productToRent);

            await _context.SaveChangesAsync();
            
            _logger.LogInformation("OrderDetail created and Product status updated for OrderID={OrderId}", order.OrderID);

            TempData["SuccessMessage"] = $"Đơn thuê của bạn đã được tạo thành công! Mã đơn: {orderCode}. Đang chuyển đến trang thanh toán...";
            
            _logger.LogInformation("Order created successfully: OrderID={OrderId}, OrderCode={OrderCode}, Redirecting to Payment/Checkout?orderId={OrderId}", 
                order.OrderID, orderCode, order.OrderID);
            
            // Redirect to payment page - MUST redirect, cannot stay on same page
            var redirectUrl = Url.Action("Checkout", "Payment", new { orderId = order.OrderID });
            _logger.LogInformation("Redirect URL generated: {RedirectUrl}", redirectUrl);
            _logger.LogInformation("=== SUCCESS: About to redirect to Payment/Checkout with orderId={OrderId} ===", order.OrderID);
            
            // Force redirect to Payment/Checkout
            return RedirectToAction(actionName: "Checkout", controllerName: "Payment", routeValues: new { orderId = order.OrderID });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating order for BikeId={BikeId}, CustomerId={CustomerId}. Exception: {ExceptionMessage}, StackTrace: {StackTrace}", 
                model.BikeId, customerId, ex.Message, ex.StackTrace);
            
            // If order was created but something failed, try to redirect to Checkout
            // Otherwise return to Book view
            try
            {
                // First, try to find order with OrderDetails (complete order)
                var lastOrderWithDetails = await _context.Orders
                    .Include(o => o.OrderDetails)
                    .Where(o => o.CustomerID == customerId && 
                           o.OrderDetails.Any(od => od.ProductID == model.BikeId))
                    .OrderByDescending(o => o.OrderDate)
                    .FirstOrDefaultAsync();
                
                if (lastOrderWithDetails != null && lastOrderWithDetails.OrderDate > DateTime.Now.AddMinutes(-5))
                {
                    _logger.LogInformation("Order with details was created but error occurred, redirecting to Checkout: OrderID={OrderId}", lastOrderWithDetails.OrderID);
                    TempData["SuccessMessage"] = "Đơn hàng đã được tạo. Đang chuyển đến trang thanh toán...";
                    return RedirectToAction(actionName: "Checkout", controllerName: "Payment", routeValues: new { orderId = lastOrderWithDetails.OrderID });
                }
                
                // If no order with details, try to find any recent order for this product
                var lastOrder = await _context.Orders
                    .Where(o => o.CustomerID == customerId && 
                           o.OrderDate > DateTime.Now.AddMinutes(-5))
                    .OrderByDescending(o => o.OrderDate)
                    .FirstOrDefaultAsync();
                
                if (lastOrder != null)
                {
                    _logger.LogInformation("Order was created but may be incomplete, redirecting to Checkout: OrderID={OrderId}", lastOrder.OrderID);
                    TempData["SuccessMessage"] = "Đơn hàng đã được tạo. Đang chuyển đến trang thanh toán...";
                    return RedirectToAction(actionName: "Checkout", controllerName: "Payment", routeValues: new { orderId = lastOrder.OrderID });
                }
            }
            catch (Exception redirectEx)
            {
                _logger.LogError(redirectEx, "Error checking for created order");
            }
            
            // Reload product for view in case of error
            if (product == null)
            {
                product = await _context.Products
                    .Include(m => m.ProductCategory)
                    .Include(m => m.Brand)
                    .FirstOrDefaultAsync(m => m.ProductID == model.BikeId);
                if (product != null)
                {
                    ViewBag.Product = product;
                }
            }
            
            TempData["ErrorMessage"] = $"Có lỗi xảy ra khi tạo đơn hàng: {ex.Message}. Vui lòng thử lại hoặc liên hệ hỗ trợ.";
            return View(model);
        }
    }

    // GET: Rental/MyRentals
    public async Task<IActionResult> MyRentals(int? page, string? statusFilter, string? paymentFilter, string? searchString)
    {
        var customerIdClaim = User.FindFirstValue("CustomerID");
        if (string.IsNullOrEmpty(customerIdClaim) || !int.TryParse(customerIdClaim, out int customerId))
        {
            TempData["ErrorMessage"] = "Vui lòng đăng nhập để xem đơn thuê.";
            return RedirectToAction("Index", "Home");
        }

        int pageSize = 10;
        int pageNumber = page ?? 1;

        var orders = _context.Orders
            .Include(r => r.OrderDetails)
                .ThenInclude(od => od.Product)
            .Include(r => r.OrderStatus)
            .Include(r => r.Payments)
                .ThenInclude(p => p.PaymentMethod)
            .Where(r => r.CustomerID == customerId)
            .AsQueryable();

        // Filter by status if provided
        if (!string.IsNullOrEmpty(statusFilter))
        {
            orders = orders.Where(r => r.OrderStatus.StatusName == statusFilter);
        }

        // Filter by payment status if provided
        if (!string.IsNullOrEmpty(paymentFilter))
        {
            if (paymentFilter == "Đã thanh toán")
            {
                orders = orders.Where(r => r.Payments.Any(p => p.Status == true));
            }
            else if (paymentFilter == "Chưa thanh toán")
            {
                orders = orders.Where(r => !r.Payments.Any(p => p.Status == true));
            }
        }

        // Search by order code
        if (!string.IsNullOrEmpty(searchString))
        {
            orders = orders.Where(r => r.OrderCode.Contains(searchString));
        }

        orders = orders.OrderByDescending(r => r.OrderDate);

        var allOrders = await orders.ToListAsync();
        
        // Load BrandName cho tất cả products trong orders
        var allProducts = allOrders.SelectMany(o => o.OrderDetails?.Select(od => od.Product) ?? Enumerable.Empty<Product>()).Distinct().ToList();
        await LoadBrandNamesAsync(allProducts);
        
        var pagedOrders = allOrders.Skip((pageNumber - 1) * pageSize).Take(pageSize).ToList();
        var pagedList = new StaticPagedList<Order>(pagedOrders, pageNumber, pageSize, allOrders.Count);
        
        ViewBag.StatusFilter = statusFilter;
        ViewBag.PaymentFilter = paymentFilter;
        ViewBag.SearchString = searchString;
        ViewBag.Statuses = new List<string> { "Chờ duyệt", "Đang thuê", "Đã trả", "Hủy" };

        return View(pagedList);
    }

    // GET: Rental/Details/{id}
    public async Task<IActionResult> Details(int id)
    {
        var customerIdClaim = User.FindFirstValue("CustomerID");
        if (string.IsNullOrEmpty(customerIdClaim) || !int.TryParse(customerIdClaim, out int customerId))
        {
            TempData["ErrorMessage"] = "Vui lòng đăng nhập để xem chi tiết đơn thuê.";
            return RedirectToAction("Index", "Home");
        }

        var order = await _context.Orders
            .Include(r => r.Customer)
            .Include(r => r.OrderDetails)
                .ThenInclude(od => od.Product)
            .Include(r => r.OrderStatus)
            .Include(r => r.Payments)
                .ThenInclude(p => p.PaymentMethod)
            .FirstOrDefaultAsync(r => r.OrderID == id && r.CustomerID == customerId);

        if (order == null)
        {
            TempData["ErrorMessage"] = "Không tìm thấy đơn thuê này.";
            return RedirectToAction(nameof(MyRentals));
        }

        // Load BrandName cho products trong order
        var products = order.OrderDetails?.Select(od => od.Product).Where(p => p != null).ToList() ?? new List<Product>();
        await LoadBrandNamesAsync(products);

        return View(order);
    }

    // POST: Rental/Cancel/{id}
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id)
    {
        if (id <= 0)
        {
            TempData["ErrorMessage"] = "Đơn thuê không hợp lệ.";
            return RedirectToAction(nameof(MyRentals));
        }

        var customerIdClaim = User.FindFirstValue("CustomerID");
        if (string.IsNullOrEmpty(customerIdClaim) || !int.TryParse(customerIdClaim, out int customerId))
        {
            TempData["ErrorMessage"] = "Vui lòng đăng nhập.";
            return RedirectToAction("Index", "Home");
        }

        var order = await _context.Orders
            .Include(r => r.OrderDetails)
            .Include(r => r.OrderStatus)
            .Include(r => r.Payments)
                .ThenInclude(p => p.PaymentMethod)
            .FirstOrDefaultAsync(r => r.OrderID == id && r.CustomerID == customerId);

        if (order == null)
        {
            TempData["ErrorMessage"] = "Không tìm thấy đơn thuê để hủy hoặc bạn không có quyền truy cập.";
            return RedirectToAction(nameof(MyRentals));
        }

        // Allow cancellation for orders in pending status
        var allowedStatuses = new[] { "Chờ duyệt", "Chờ xác nhận", "Pending" };
        if (!allowedStatuses.Contains(order.OrderStatus.StatusName))
        {
            TempData["ErrorMessage"] = "Chỉ có thể hủy đơn thuê đang ở trạng thái 'Chờ duyệt' hoặc 'Chờ xác nhận'.";
            return RedirectToAction(nameof(MyRentals));
        }

        // Check if already paid - allow cancellation for online payments or unpaid orders
        var paidPayments = await _context.Payments
            .Include(p => p.PaymentMethod)
            .Where(p => p.OrderID == id && p.Status == true)
            .ToListAsync();

        if (paidPayments.Any())
        {
            // Check if payment is online payment - allow cancellation for online payments
            var isOnlinePayment = paidPayments.Any(p => 
                p.PaymentMethod != null && 
                (p.PaymentMethod.PaymentMethodName == "Online" || 
                 p.PaymentMethod.PaymentMethodName.Contains("Online") || 
                 p.PaymentMethod.PaymentMethodName.Contains("Chuyển khoản")));
            
            var isCashPayment = paidPayments.Any(p => 
                p.PaymentMethod != null && 
                (p.PaymentMethod.PaymentMethodName == "Tiền mặt" || 
                 p.PaymentMethod.PaymentMethodName.Contains("Tiền mặt")));
            
            if (isCashPayment)
            {
                // Don't allow cancellation for cash payments
                TempData["ErrorMessage"] = "Không thể hủy đơn thuê đã thanh toán tiền mặt. Vui lòng liên hệ hỗ trợ.";
                return RedirectToAction(nameof(MyRentals));
            }
            else if (isOnlinePayment)
            {
                // Allow cancellation for online payments - mark payment as cancelled/refunded
                foreach (var payment in paidPayments)
                {
                    payment.Status = false; // Mark as cancelled/refunded
                    payment.Note = (payment.Note ?? "") + $" [Đã hủy/hoàn tiền khi hủy đơn - {DateTime.Now.ToString("dd/MM/yyyy HH:mm")}]";
                    _context.Update(payment);
                }
                _logger.LogInformation("Allowing cancellation of online payment for OrderID={OrderId}", id);
            }
        }
        // If no paid payments, allow cancellation (unpaid order)

        // Update order status to Cancelled
        var cancelledStatus = await _context.OrderStatuses
            .FirstOrDefaultAsync(s => s.StatusName == "Hủy" || s.StatusName == "Cancel" || s.StatusName == "Cancelled");
        
        if (cancelledStatus == null)
        {
            // Create cancelled status if it doesn't exist
            cancelledStatus = new OrderStatus
            {
                StatusName = "Hủy",
                Description = "Đơn hàng đã bị hủy"
            };
            _context.OrderStatuses.Add(cancelledStatus);
            await _context.SaveChangesAsync();
            _logger.LogInformation("Created OrderStatus 'Hủy' with ID={StatusId}", cancelledStatus.StatusID);
        }

        // Update order status
        order.OrderStatusID = cancelledStatus.StatusID;
        order.ModifiedDate = DateTime.Now;
        order.Note = (order.Note ?? "") + " [Hủy bởi khách hàng: " + DateTime.Now.ToString("dd/MM/yyyy HH:mm") + "]";
        _context.Update(order);

        // Revert product status to available
        foreach (var detail in order.OrderDetails)
        {
            var product = await _context.Products.FindAsync(detail.ProductID);
            if (product != null)
            {
                product.Status = "Sẵn sàng";
                _context.Update(product);
                _logger.LogInformation("Reverted Product {ProductID} status to 'Sẵn sàng'", product.ProductID);
            }
        }

        try
        {
            await _context.SaveChangesAsync();
            _logger.LogInformation("Order {OrderID} cancelled successfully. Status updated to 'Hủy'", order.OrderID);
            TempData["SuccessMessage"] = "Đơn thuê đã được hủy thành công.";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error saving cancelled order {OrderID}", order.OrderID);
            TempData["ErrorMessage"] = "Có lỗi xảy ra khi hủy đơn hàng. Vui lòng thử lại hoặc liên hệ hỗ trợ.";
            return RedirectToAction(nameof(MyRentals));
        }
        
        return RedirectToAction(nameof(MyRentals));
    }

    // GET: Rental/Review/{id}
    [HttpGet]
    public async Task<IActionResult> Review(int id)
    {
        try
        {
            var customerIdClaim = User.FindFirstValue("CustomerID");
            if (string.IsNullOrEmpty(customerIdClaim) || !int.TryParse(customerIdClaim, out int customerId))
            {
                _logger.LogWarning("Review: Customer not logged in");
                TempData["ErrorMessage"] = "Vui lòng đăng nhập.";
                return RedirectToAction("Index", "Home");
            }

            _logger.LogInformation("Review GET called: OrderID={OrderId}, CustomerID={CustomerId}", id, customerId);

            var order = await _context.Orders
                .Include(r => r.OrderDetails)
                    .ThenInclude(od => od.Product)
                .Include(r => r.OrderStatus)
                .FirstOrDefaultAsync(r => r.OrderID == id && r.CustomerID == customerId);

            if (order == null)
            {
                _logger.LogWarning("Review: Order not found: OrderID={OrderId}, CustomerID={CustomerId}", id, customerId);
                TempData["ErrorMessage"] = "Không tìm thấy đơn thuê này.";
                return RedirectToAction(nameof(MyRentals));
            }

            _logger.LogInformation("Review: Order found: OrderID={OrderId}, StatusName={StatusName}, Phone={Phone}", 
                order.OrderID, order.OrderStatus?.StatusName, order.Phone);

            // Chỉ cho phép đánh giá khi đơn đã hoàn thành (Đã trả, Đã trả xe, hoặc Hoàn thành)
            var completedStatuses = new[] { "Đã trả", "Đã trả xe", "Hoàn thành" };
            if (order.OrderStatus == null || !completedStatuses.Contains(order.OrderStatus.StatusName))
            {
                _logger.LogWarning("Review: Order status not completed: OrderID={OrderId}, StatusName={StatusName}", 
                    order.OrderID, order.OrderStatus?.StatusName);
                TempData["ErrorMessage"] = "Chỉ có thể đánh giá đơn thuê đã hoàn thành.";
                return RedirectToAction(nameof(MyRentals));
            }

            // Check if already reviewed - ProductReview doesn't have CustomerID/OrderID, check by product
            // Lấy danh sách ProductIDs từ order trước (client-side) để tránh lỗi LINQ translation
            var productIds = order.OrderDetails?.Select(od => od.ProductID).ToList() ?? new List<int>();
            
            if (productIds.Count == 0)
            {
                _logger.LogWarning("Review: Order has no products: OrderID={OrderId}", order.OrderID);
                TempData["ErrorMessage"] = "Đơn thuê này không có sản phẩm nào.";
                return RedirectToAction(nameof(MyRentals));
            }

            // Kiểm tra existing review - chỉ kiểm tra nếu có Phone
            if (!string.IsNullOrEmpty(order.Phone))
            {
                var existingReview = await _context.ProductReviews
                    .Where(r => productIds.Contains(r.ProductID) && r.Phone == order.Phone)
                    .FirstOrDefaultAsync();

                if (existingReview != null)
                {
                    _logger.LogInformation("Review: Already reviewed: OrderID={OrderId}, ProductID={ProductId}", 
                        order.OrderID, existingReview.ProductID);
                    TempData["InfoMessage"] = "Bạn đã đánh giá đơn thuê này rồi.";
                    return RedirectToAction(nameof(MyRentals));
                }
            }

            // Load BrandName cho products trong order
            var products = order.OrderDetails?.Select(od => od.Product).Where(p => p != null).ToList() ?? new List<Product>();
            await LoadBrandNamesAsync(products);

            ViewBag.Order = order;
            _logger.LogInformation("Review: Page loaded successfully: OrderID={OrderId}", order.OrderID);
            return View();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error loading Review page: OrderID={OrderId}, Exception: {ExceptionMessage}, StackTrace: {StackTrace}", 
                id, ex.Message, ex.StackTrace);
            TempData["ErrorMessage"] = "Có lỗi xảy ra khi tải trang đánh giá. Vui lòng thử lại.";
            return RedirectToAction(nameof(MyRentals));
        }
    }

    // POST: Rental/Review
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Review(int orderId, int productId, int rating, string? comment)
    {
        if (orderId <= 0 || productId <= 0)
        {
            TempData["ErrorMessage"] = "Thông tin không hợp lệ.";
            return RedirectToAction(nameof(MyRentals));
        }

        // Validate rating
        if (rating < 1 || rating > 5)
        {
            TempData["ErrorMessage"] = "Đánh giá phải từ 1 đến 5 sao.";
            return RedirectToAction(nameof(MyRentals));
        }

        var customerIdClaim = User.FindFirstValue("CustomerID");
        if (string.IsNullOrEmpty(customerIdClaim) || !int.TryParse(customerIdClaim, out int customerId))
        {
            TempData["ErrorMessage"] = "Vui lòng đăng nhập.";
            return RedirectToAction("Index", "Home");
        }

        var order = await _context.Orders
            .Include(r => r.OrderDetails)
            .Include(r => r.OrderStatus)
            .FirstOrDefaultAsync(r => r.OrderID == orderId && r.CustomerID == customerId);

        if (order == null)
        {
            TempData["ErrorMessage"] = "Không tìm thấy đơn thuê này hoặc bạn không có quyền truy cập.";
            return RedirectToAction(nameof(MyRentals));
        }

        // Chỉ cho phép đánh giá khi đơn đã hoàn thành (Đã trả, Đã trả xe, hoặc Hoàn thành)
        var completedStatuses = new[] { "Đã trả", "Đã trả xe", "Hoàn thành" };
        if (order.OrderStatus == null || !completedStatuses.Contains(order.OrderStatus.StatusName))
        {
            TempData["ErrorMessage"] = "Chỉ có thể đánh giá đơn thuê đã hoàn thành.";
            return RedirectToAction(nameof(MyRentals));
        }

        // Verify product belongs to this order
        if (!order.OrderDetails.Any(od => od.ProductID == productId))
        {
            TempData["ErrorMessage"] = "Xe này không thuộc đơn thuê này.";
            return RedirectToAction(nameof(MyRentals));
        }

        // Get customer info for review
        var customer = await _context.Customers.FindAsync(customerId);
        if (customer == null)
        {
            TempData["ErrorMessage"] = "Không tìm thấy thông tin khách hàng.";
            return RedirectToAction(nameof(MyRentals));
        }

        // Check if already reviewed for this product
        var existingReview = await _context.ProductReviews
            .FirstOrDefaultAsync(r => r.ProductID == productId && r.Phone == customer.Phone);

        if (existingReview != null)
        {
            TempData["ErrorMessage"] = "Bạn đã đánh giá xe này rồi.";
            return RedirectToAction(nameof(MyRentals));
        }

        // Validate comment length
        if (!string.IsNullOrEmpty(comment) && comment.Length > 500)
        {
            TempData["ErrorMessage"] = "Nhận xét không được vượt quá 500 ký tự.";
            return RedirectToAction(nameof(MyRentals));
        }

        var review = new ProductReview
        {
            ProductID = productId,
            CustomerName = customer.FullName,
            Phone = customer.Phone,
            Rating = rating,
            Comment = comment,
            ReviewDate = DateTime.Now,
            IsApproved = true // Auto approve for now
        };

        _context.Add(review);
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = "Cảm ơn bạn đã đánh giá!";
        return RedirectToAction(nameof(MyRentals));
    }

    // Helper method để load BrandName cho products
    private async Task LoadBrandNamesAsync(List<Product> products)
    {
        if (products == null || !products.Any()) return;

        try
        {
            var brandIds = products.Where(p => p.BrandID.HasValue).Select(p => p.BrandID.Value).Distinct().ToList();
            if (!brandIds.Any()) return;

            // Query BrandName từ database bằng raw SQL
            var brandNames = new List<BrandInfo>();
            try
            {
                // Query tất cả brands một lần - validate brandIds trước để đảm bảo an toàn
                // Vì brandIds đã được validate là int từ database, nên an toàn để dùng
                if (brandIds.Any(id => id <= 0))
                {
                    throw new ArgumentException("Invalid brand IDs");
                }
                var brandIdList = string.Join(",", brandIds);
#pragma warning disable CA2100 // Review SQL queries for security vulnerabilities
                // Safe because brandIds are validated integers from database
                var results = await _context.Database
                    .SqlQueryRaw<BrandInfo>($"SELECT BrandId, Title AS BrandName FROM tb_ProductBrand WHERE BrandId IN ({brandIdList})")
                    .ToListAsync();
#pragma warning restore CA2100
                brandNames.AddRange(results);
            }
            catch (Exception ex)
            {
                _logger?.LogWarning(ex, "Error loading brands in batch, trying individual queries");
                // Fallback: query từng brand một - sử dụng parameterized query
                foreach (var brandId in brandIds)
                {
                    try
                    {
                        if (brandId <= 0) continue;
                        var brandName = await _context.Database
                            .SqlQueryRaw<string>("SELECT Title FROM tb_ProductBrand WHERE BrandId = {0}", brandId)
                            .FirstOrDefaultAsync();
                        if (!string.IsNullOrEmpty(brandName))
                        {
                            brandNames.Add(new BrandInfo { BrandId = brandId, BrandName = brandName });
                        }
                    }
                    catch
                    {
                        // Ignore individual brand errors
                    }
                }
            }

            if (brandNames.Any())
            {
                var brandDict = brandNames.ToDictionary(b => b.BrandId, b => b.BrandName);
                foreach (var product in products)
                {
                    if (product.BrandID.HasValue && brandDict.ContainsKey(product.BrandID.Value))
                    {
                        product.Brand = new ProductBrand { BrandID = product.BrandID.Value, BrandName = brandDict[product.BrandID.Value] };
                    }
                }
            }
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Error in LoadBrandNamesAsync");
            // Không throw exception để products vẫn hiển thị được
        }
    }
}
