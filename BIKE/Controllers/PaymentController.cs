using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using BIKE.Data;
using BIKE.Models;
using BIKE.Models.ViewModels;
using BIKE.Services;
using X.PagedList;
using X.PagedList.Mvc.Core;

namespace BIKE.Controllers;

[Authorize]
public class PaymentController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly ILogger<PaymentController> _logger;
    private readonly VietQrService _vietQrService;

    public PaymentController(ApplicationDbContext context, ILogger<PaymentController> logger, VietQrService vietQrService)
    {
        _context = context;
        _logger = logger;
        _vietQrService = vietQrService;
    }

    // GET: Payment/TestCheckout (for debugging)
    [HttpGet]
    public IActionResult TestCheckout()
    {
        return View();
    }

    // GET: Payment/Checkout?orderId={orderId}
    [HttpGet]
    public async Task<IActionResult> Checkout(int orderId)
    {
        _logger.LogInformation("Checkout GET called with orderId={OrderId}", orderId);
        
        var customerIdClaim = User.FindFirstValue("CustomerID");
        if (string.IsNullOrEmpty(customerIdClaim) || !int.TryParse(customerIdClaim, out int customerId))
        {
            _logger.LogWarning("User not authenticated for Checkout");
            TempData["ErrorMessage"] = "Vui lòng đăng nhập để thanh toán.";
            return RedirectToAction("Index", "Home");
        }

        _logger.LogInformation("Loading order: OrderID={OrderId}, CustomerID={CustomerId}", orderId, customerId);

        var order = await _context.Orders
            .Include(r => r.Customer)
            .Include(r => r.OrderDetails)
                .ThenInclude(od => od.Product)
                    .ThenInclude(p => p.Brand)
            .Include(r => r.OrderDetails)
                .ThenInclude(od => od.Product)
                    .ThenInclude(p => p.ProductCategory)
            .Include(r => r.OrderStatus)
            .Include(r => r.Payments)
            .FirstOrDefaultAsync(r => r.OrderID == orderId && r.CustomerID == customerId);

        if (order == null)
        {
            _logger.LogWarning("Order not found: OrderID={OrderId}, CustomerID={CustomerId}", orderId, customerId);
            TempData["ErrorMessage"] = "Không tìm thấy đơn hàng này.";
            return RedirectToAction("MyRentals", "Rental");
        }
        
        // Log order status for debugging
        _logger.LogInformation("Order found: OrderID={OrderId}, OrderCode={OrderCode}, OrderStatusID={OrderStatusId}, OrderStatusName={OrderStatusName}, OrderDetailsCount={Count}", 
            order.OrderID, order.OrderCode, order.OrderStatusID, order.OrderStatus?.StatusName ?? "NULL", order.OrderDetails?.Count ?? 0);
        
        // Check if order is cancelled - only check if OrderStatus is loaded
        if (order.OrderStatus != null)
        {
            var statusName = order.OrderStatus.StatusName;
            if (statusName == "Hủy" || statusName == "Cancel" || statusName == "Cancelled")
            {
                _logger.LogWarning("Attempted to checkout cancelled order: OrderID={OrderId}, Status={Status}", orderId, statusName);
                TempData["ErrorMessage"] = "Không thể thanh toán cho đơn hàng đã bị hủy.";
                return RedirectToAction("MyRentals", "Rental");
            }
        }
        else
        {
            // If OrderStatus is null, try to load it
            _logger.LogWarning("OrderStatus is null for OrderID={OrderId}, OrderStatusID={OrderStatusId}. Attempting to load...", orderId, order.OrderStatusID);
            if (order.OrderStatusID > 0)
            {
                order.OrderStatus = await _context.OrderStatuses.FindAsync(order.OrderStatusID);
                if (order.OrderStatus != null && (order.OrderStatus.StatusName == "Hủy" || order.OrderStatus.StatusName == "Cancel" || order.OrderStatus.StatusName == "Cancelled"))
                {
                    _logger.LogWarning("Order is cancelled after loading status: OrderID={OrderId}, Status={Status}", orderId, order.OrderStatus.StatusName);
                    TempData["ErrorMessage"] = "Không thể thanh toán cho đơn hàng đã bị hủy.";
                    return RedirectToAction("MyRentals", "Rental");
                }
            }
        }
        
        // Validate order has details - if null or empty, try to reload
        if (order.OrderDetails == null || !order.OrderDetails.Any())
        {
            _logger.LogWarning("Order {OrderId} has no order details in navigation property. Attempting to reload...", orderId);
            
            // Try to reload OrderDetails from database
            var orderDetails = await _context.OrderDetails
                .Include(od => od.Product)
                    .ThenInclude(p => p.Brand)
                .Include(od => od.Product)
                    .ThenInclude(p => p.ProductCategory)
                .Where(od => od.OrderID == orderId)
                .ToListAsync();
            
            if (orderDetails != null && orderDetails.Any())
            {
                _logger.LogInformation("Successfully reloaded {Count} OrderDetails for OrderID={OrderId}", orderDetails.Count, orderId);
                order.OrderDetails = orderDetails;
            }
            else
            {
                _logger.LogError("Order {OrderId} has no order details after reload. Order may be incomplete.", orderId);
                TempData["ErrorMessage"] = "Đơn hàng không hợp lệ hoặc chưa hoàn tất. Vui lòng thử lại sau vài giây hoặc liên hệ hỗ trợ.";
                return RedirectToAction("MyRentals", "Rental");
            }
        }

        // Check if payment record already exists
        var hasPayment = await _context.Payments
            .AnyAsync(p => p.OrderID == orderId);

        if (hasPayment)
        {
            // If already paid, redirect to invoice
            var hasCompletedPayment = await _context.Payments
                .AnyAsync(p => p.OrderID == orderId && p.Status == true);
            
            if (hasCompletedPayment)
            {
                TempData["InfoMessage"] = "Đơn hàng này đã được thanh toán.";
                return RedirectToAction("Invoice", new { orderId = orderId });
            }
            
            // If payment exists but not paid yet, redirect to invoice
            TempData["InfoMessage"] = "Phương thức thanh toán đã được chọn. Vui lòng đến quán để thanh toán.";
            return RedirectToAction("Invoice", new { orderId = orderId });
        }
        
        // Calculate rental days
        var rentalDays = (order.ReturnDate - order.RentDate).Days + 1;
        var totalAmount = order.TotalAmount ?? 0;
        var depositAmount = order.DepositAmount ?? 0;

        _logger.LogInformation("Calculated: RentalDays={RentalDays}, TotalAmount={TotalAmount}, DepositAmount={DepositAmount}", 
            rentalDays, totalAmount, depositAmount);

        // Load PaymentMethods from database
        var paymentMethods = await _context.PaymentMethods
            .Where(pm => pm.IsActive)
            .ToListAsync();

        // Ensure we have at least 2 payment methods (Tiền mặt and Online)
        if (!paymentMethods.Any(pm => pm.PaymentMethodName == "Tiền mặt"))
        {
            var cashMethod = new PaymentMethod
            {
                PaymentMethodName = "Tiền mặt",
                Description = "Thanh toán tiền mặt tại quán khi nhận xe",
                IsActive = true
            };
            _context.PaymentMethods.Add(cashMethod);
            await _context.SaveChangesAsync();
            paymentMethods.Add(cashMethod);
            _logger.LogInformation("Created PaymentMethod: Tiền mặt");
        }

        if (!paymentMethods.Any(pm => pm.PaymentMethodName == "Online" || pm.PaymentMethodName == "Chuyển khoản online"))
        {
            var onlineMethod = new PaymentMethod
            {
                PaymentMethodName = "Online",
                Description = "Thanh toán online qua chuyển khoản ngân hàng",
                IsActive = true
            };
            _context.PaymentMethods.Add(onlineMethod);
            await _context.SaveChangesAsync();
            paymentMethods.Add(onlineMethod);
            _logger.LogInformation("Created PaymentMethod: Online");
        }

        // Reload to get IDs
        paymentMethods = await _context.PaymentMethods
            .Where(pm => pm.IsActive)
            .ToListAsync();

        // Create view model for checkout
        var viewModel = new PaymentCheckoutViewModel
        {
            Order = order,
            RentalDays = rentalDays,
            TotalAmount = totalAmount,
            DepositAmount = depositAmount,
            RemainingAmount = totalAmount - depositAmount,
            PaymentMethods = paymentMethods,
            SelectedPaymentMethodId = paymentMethods.FirstOrDefault()?.PaymentMethodID ?? 0
        };

        _logger.LogInformation("Checkout page loaded successfully for OrderID={OrderId}, OrderCode={OrderCode}, PaymentMethodsCount={Count}", 
            orderId, order.OrderCode, paymentMethods.Count);

        return View(viewModel);
    }

    // POST: Payment/ProcessPayment
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ProcessPayment(int orderId, int paymentMethodId)
    {
        _logger.LogInformation("ProcessPayment called: OrderID={OrderId}, PaymentMethodId={PaymentMethodId}", orderId, paymentMethodId);

        if (orderId <= 0)
        {
            TempData["ErrorMessage"] = "Đơn hàng không hợp lệ.";
            return RedirectToAction("MyRentals", "Rental");
        }

        if (paymentMethodId <= 0)
        {
            TempData["ErrorMessage"] = "Vui lòng chọn phương thức thanh toán.";
            return RedirectToAction("Checkout", new { orderId = orderId });
        }

        var customerIdClaim = User.FindFirstValue("CustomerID");
        if (string.IsNullOrEmpty(customerIdClaim) || !int.TryParse(customerIdClaim, out int customerId))
        {
            TempData["ErrorMessage"] = "Vui lòng đăng nhập.";
            return RedirectToAction("Index", "Home");
        }

        var order = await _context.Orders
            .Include(o => o.OrderStatus)
            .FirstOrDefaultAsync(r => r.OrderID == orderId && r.CustomerID == customerId);

        if (order == null)
        {
            _logger.LogWarning("Order not found: OrderID={OrderId}, CustomerID={CustomerId}", orderId, customerId);
            TempData["ErrorMessage"] = "Không tìm thấy đơn hàng này hoặc bạn không có quyền truy cập.";
            return RedirectToAction("MyRentals", "Rental");
        }

        // Check if order is cancelled
        if (order.OrderStatus?.StatusName == "Hủy" || order.OrderStatus?.StatusName == "Cancel" || order.OrderStatus?.StatusName == "Cancelled")
        {
            _logger.LogWarning("Attempted to process payment for cancelled order: OrderID={OrderId}, Status={Status}", orderId, order.OrderStatus?.StatusName);
            TempData["ErrorMessage"] = "Không thể thanh toán cho đơn hàng đã bị hủy.";
            return RedirectToAction("MyRentals", "Rental");
        }

        // Check if already paid
        var hasCompletedPayment = await _context.Payments
            .AnyAsync(p => p.OrderID == orderId && p.Status == true);

        if (hasCompletedPayment)
        {
            TempData["InfoMessage"] = "Đơn hàng này đã được thanh toán.";
            return RedirectToAction("Invoice", new { orderId = orderId });
        }

        if (order.TotalAmount <= 0)
        {
            TempData["ErrorMessage"] = "Số tiền thanh toán không hợp lệ.";
            return RedirectToAction("Checkout", new { orderId = orderId });
        }

        // Get payment method from database
        var paymentMethod = await _context.PaymentMethods
            .FirstOrDefaultAsync(pm => pm.PaymentMethodID == paymentMethodId && pm.IsActive);
        
        if (paymentMethod == null)
        {
            _logger.LogWarning("PaymentMethod not found: PaymentMethodId={PaymentMethodId}", paymentMethodId);
            TempData["ErrorMessage"] = "Phương thức thanh toán không hợp lệ.";
            return RedirectToAction("Checkout", new { orderId = orderId });
        }

        // Determine payment status and transaction code based on payment method
        bool paymentStatus;
        string transactionCode;
        string note;

        if (paymentMethod.PaymentMethodName == "Tiền mặt" || paymentMethod.PaymentMethodName.Contains("Tiền mặt"))
        {
            // Cash payment - not paid yet, will be paid at store
            paymentStatus = false;
            transactionCode = "CASH_" + order.OrderCode + "_" + DateTime.Now.ToString("yyyyMMddHHmmss");
            note = $"Thanh toán tiền mặt tại quán - Đơn hàng {order.OrderCode}. Khách sẽ thanh toán khi đến quán nhận xe.";
        }
        else if (paymentMethod.PaymentMethodName == "Online" || paymentMethod.PaymentMethodName.Contains("Online") || paymentMethod.PaymentMethodName.Contains("Chuyển khoản"))
        {
            // Online payment - marked as paid (since it's just UI, no real gateway)
            paymentStatus = true;
            transactionCode = "ONLINE_" + order.OrderCode + "_" + DateTime.Now.ToString("yyyyMMddHHmmss");
            note = $"Thanh toán online - Đơn hàng {order.OrderCode}. Đã thanh toán qua chuyển khoản ngân hàng.";
        }
        else
        {
            // Default: treat as pending
            paymentStatus = false;
            transactionCode = "PAY_" + order.OrderCode + "_" + DateTime.Now.ToString("yyyyMMddHHmmss");
            note = $"Thanh toán - Đơn hàng {order.OrderCode}";
        }

        // Create payment record
        var payment = new Payment
        {
            OrderID = orderId,
            PaymentDate = DateTime.Now,
            PaymentMethodId = paymentMethod.PaymentMethodID,
            TransactionCode = transactionCode,
            Amount = order.TotalAmount ?? 0,
            Status = paymentStatus,
            Note = note
        };

        _context.Add(payment);
        
        // Update order payment status
        order.PaymentStatus = paymentStatus ? 1 : 0; // 1 = Paid, 0 = Unpaid
        order.PaymentMethodId = paymentMethod.PaymentMethodID;
        order.Note = (order.Note ?? "") + $" [Khách chọn {paymentMethod.PaymentMethodName} - {DateTime.Now.ToString("dd/MM/yyyy HH:mm")}]";
        _context.Update(order);
        
        try
        {
            await _context.SaveChangesAsync();
            _logger.LogInformation("Payment record created for OrderID={OrderId}, PaymentMethod={Method}, Status={Status}", 
                orderId, paymentMethod.PaymentMethodName, paymentStatus);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error saving payment for OrderID={OrderId}", orderId);
            TempData["ErrorMessage"] = "Có lỗi xảy ra khi lưu thông tin thanh toán. Vui lòng thử lại.";
            return RedirectToAction("Checkout", new { orderId = orderId });
        }

        if (paymentStatus)
        {
            TempData["SuccessMessage"] = "Đơn hàng đã được thanh toán thành công! Cảm ơn bạn đã sử dụng dịch vụ.";
        }
        else
        {
            TempData["SuccessMessage"] = "Đơn hàng đã được ghi nhận! Vui lòng đến quán để thanh toán tiền mặt và nhận xe.";
        }
        
        return RedirectToAction("Invoice", new { orderId = orderId });
    }

    // GET: Payment/Invoice/{orderId}
    [HttpGet]
    public async Task<IActionResult> Invoice(int orderId)
    {
        var customerIdClaim = User.FindFirstValue("CustomerID");
        if (string.IsNullOrEmpty(customerIdClaim) || !int.TryParse(customerIdClaim, out int customerId))
        {
            TempData["ErrorMessage"] = "Vui lòng đăng nhập để xem hóa đơn.";
            return RedirectToAction("Index", "Home");
        }

        var order = await _context.Orders
            .Include(r => r.Customer)
            .Include(r => r.OrderDetails)
                .ThenInclude(od => od.Product)
                    .ThenInclude(p => p.Brand)
            .Include(r => r.OrderDetails)
                .ThenInclude(od => od.Product)
                    .ThenInclude(p => p.ProductCategory)
            .Include(r => r.OrderStatus)
            .Include(r => r.Payments)
                .ThenInclude(p => p.PaymentMethod)
            .FirstOrDefaultAsync(r => r.OrderID == orderId && r.CustomerID == customerId);

        if (order == null)
        {
            TempData["ErrorMessage"] = "Không tìm thấy đơn hàng này.";
            return RedirectToAction("MyRentals", "Rental");
        }

        // Calculate rental days
        var rentalDays = (order.ReturnDate - order.RentDate).Days + 1;
        ViewBag.RentalDays = rentalDays;

        // Get payment info
        var payment = order.Payments?.OrderByDescending(p => p.PaymentDate).FirstOrDefault();
        
        // If no payment exists, redirect back to checkout to complete payment
        if (payment == null)
        {
            _logger.LogWarning("No payment found for OrderID={OrderId}, redirecting to Checkout", orderId);
            TempData["InfoMessage"] = "Vui lòng hoàn tất thông tin thanh toán.";
            return RedirectToAction("Checkout", new { orderId = orderId });
        }
        
        ViewBag.Payment = payment;

        // Generate QR if paid via VietQR
        if (payment != null && payment.Status == true && 
            (payment.PaymentMethod?.PaymentMethodName == "VietQR" || payment.PaymentMethod?.PaymentMethodName == "Chuyển khoản"))
        {
            try
            {
                var qrUrl = _vietQrService.GenerateQrUrl(order.OrderCode, order.TotalAmount ?? 0, "Thue xe");
                ViewBag.QrCodeUrl = qrUrl;
            }
            catch
            {
                // Ignore QR generation errors
            }
        }

        return View(order);
    }

    // GET: Payment/History
    [HttpGet]
    public async Task<IActionResult> History(int? page)
    {
        var customerIdClaim = User.FindFirstValue("CustomerID");
        if (string.IsNullOrEmpty(customerIdClaim) || !int.TryParse(customerIdClaim, out int customerId))
        {
            TempData["ErrorMessage"] = "Vui lòng đăng nhập để xem lịch sử thanh toán.";
            return RedirectToAction("Index", "Home");
        }

        int pageSize = 10;
        int pageNumber = page ?? 1;

        var payments = _context.Payments
            .Include(p => p.Order)
                .ThenInclude(o => o.OrderDetails)
                    .ThenInclude(od => od.Product)
            .Where(p => p.Order.CustomerID == customerId)
            .OrderByDescending(p => p.PaymentDate)
            .AsQueryable();

        var allPayments = await payments.ToListAsync();
        var pagedPayments = allPayments.Skip((pageNumber - 1) * pageSize).Take(pageSize).ToList();
        var pagedList = new StaticPagedList<Payment>(pagedPayments, pageNumber, pageSize, allPayments.Count);

        return View(pagedList);
    }
}
