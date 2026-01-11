using System.Diagnostics;
using BIKE.Models;
using BIKE.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;

namespace BIKE.Controllers;

public class HomeController : Controller
{
    private readonly ILogger<HomeController> _logger;
    private readonly ApplicationDbContext _context;

    public HomeController(ILogger<HomeController> logger, ApplicationDbContext context)
    {
        _logger = logger;
        _context = context;
    }

    public async Task<IActionResult> Index()
    {
        try
        {
         
            var featuredProducts = await _context.Products
                .Where(p => p.IsActive == true)
                .OrderByDescending(p => p.IsHome)
                .ThenByDescending(p => p.ProductID)
                .Take(6)
                .ToListAsync();

            try
            {
                await LoadBrandNamesAsync(featuredProducts);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Error loading brand names, but continuing to display products");
            }

            // Lấy các đánh giá gần đây (testimonials)
            try
            {
                var testimonials = await _context.ProductReviews
                    .Where(r => r.IsApproved == true && r.Rating >= 4)
                    .OrderByDescending(r => r.ReviewDate)
                    .Take(5)
                    .ToListAsync();
                ViewBag.Testimonials = testimonials;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Error loading testimonials");
                ViewBag.Testimonials = null;
            }

            // Lấy các bài blog gần đây
            try
            {
                var recentPosts = await _context.Blogs
                    .Include(b => b.BlogComments)
                    .Where(b => b.IsPublished == true)
                    .OrderByDescending(b => b.PostedDate ?? DateTime.MinValue)
                    .Take(3)
                    .ToListAsync();
                ViewBag.RecentPosts = recentPosts;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Error loading recent posts");
                ViewBag.RecentPosts = null;
            }

            // Lấy thống kê
            try
            {
                ViewBag.TotalBikes = await _context.Products.CountAsync(p => p.IsActive == true);
                ViewBag.TotalCustomers = await _context.Customers.CountAsync();
                ViewBag.TotalRentals = await _context.Orders.CountAsync();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Error loading statistics");
                ViewBag.TotalBikes = 0;
                ViewBag.TotalCustomers = 0;
                ViewBag.TotalRentals = 0;
            }

            ViewBag.FeaturedProducts = featuredProducts;
            return View();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error loading index page");
            ViewBag.Error = $"Lỗi khi tải dữ liệu: {ex.Message}";
            ViewBag.FeaturedProducts = new List<Product>();
            ViewBag.Testimonials = null;
            ViewBag.RecentPosts = null;
            ViewBag.TotalBikes = 0;
            ViewBag.TotalCustomers = 0;
            ViewBag.TotalRentals = 0;
            return View();
        }
    }

    public async Task<IActionResult> About()
    {
        try
        {
            // Lấy các đánh giá đã được duyệt để hiển thị
            var reviews = await _context.ProductReviews
                .Include(r => r.Product)
                .Where(r => r.IsApproved == true && !string.IsNullOrEmpty(r.Comment))
                .OrderByDescending(r => r.ReviewDate)
                .Take(10)
                .ToListAsync();
            ViewBag.Reviews = reviews;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error loading reviews for About page");
            ViewBag.Reviews = new List<ProductReview>();
        }
        return View();
    }

    public IActionResult Services()
    {
        return View();
    }

    public async Task<IActionResult> Pricing()
    {
        try
        {
            var products = await _context.Products
                .Where(p => p.IsActive == true)
                .OrderByDescending(p => p.ProductID)
                .ToListAsync();

            try
            {
                await LoadBrandNamesAsync(products);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Error loading brand names, but continuing to display products");
            }

            // Load ProductCategories để map với các loại xe
            var categories = await _context.ProductCategories
                .Where(c => c.IsActive == true)
                .ToListAsync();

            // Map các loại xe với categoryId
            var xeSoCategory = categories.FirstOrDefault(c => 
                c.CategoryName.Contains("Số") || c.CategoryName.Contains("số") || 
                (c.Alias != null && (c.Alias.Contains("xe-so") || c.Alias.Contains("so"))));
            
            var xeTayGaCategory = categories.FirstOrDefault(c => 
                c.CategoryName.Contains("Tay Ga") || c.CategoryName.Contains("tay ga") || 
                (c.Alias != null && (c.Alias.Contains("xe-tay-ga") || c.Alias.Contains("tay-ga"))));
            
            var xeConTayCategory = categories.FirstOrDefault(c => 
                c.CategoryName.Contains("Côn Tay") || c.CategoryName.Contains("côn tay") || 
                (c.Alias != null && (c.Alias.Contains("xe-con-tay") || c.Alias.Contains("con-tay"))));

            ViewBag.Products = products;
            ViewBag.XeSoCategoryId = xeSoCategory?.ProductCategoryID;
            ViewBag.XeTayGaCategoryId = xeTayGaCategory?.ProductCategoryID;
            ViewBag.XeConTayCategoryId = xeConTayCategory?.ProductCategoryID;
            return View();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error loading pricing page");
            ViewBag.Error = $"Lỗi khi tải dữ liệu: {ex.Message}";
            return View();
        }
    }

    public async Task<IActionResult> Cars(string? searchString, int? categoryId, int? brandId, decimal? minPrice, decimal? maxPrice, string? sortBy)
    {
        try
        {
            var query = _context.Products
                .Where(p => p.IsActive == true)
                .AsQueryable();

            // Tìm kiếm
            if (!string.IsNullOrEmpty(searchString))
            {
                query = query.Where(p => p.ProductName.Contains(searchString) || 
                                         p.LicensePlate.Contains(searchString) ||
                                         (p.Description != null && p.Description.Contains(searchString)));
            }

            // Filter theo ProductCategory
            if (categoryId.HasValue)
            {
                query = query.Where(p => p.ProductCategoryID == categoryId);
            }

            // Filter theo Brand
            if (brandId.HasValue)
            {
                query = query.Where(p => p.BrandID == brandId);
            }

            // Filter theo giá
            if (minPrice.HasValue)
            {
                query = query.Where(p => p.PricePerDay >= minPrice);
            }

            if (maxPrice.HasValue)
            {
                query = query.Where(p => p.PricePerDay <= maxPrice);
            }

            // Sắp xếp
            switch (sortBy)
            {
                case "price_asc":
                    query = query.OrderBy(p => p.PricePerDay ?? 0);
                    break;
                case "price_desc":
                    query = query.OrderByDescending(p => p.PricePerDay ?? 0);
                    break;
                case "name_asc":
                    query = query.OrderBy(p => p.ProductName);
                    break;
                default:
                    query = query.OrderByDescending(p => p.ProductID);
                    break;
            }

            var products = await query.ToListAsync();
            
            await LoadBrandNamesAsync(products);
            
            _logger.LogInformation($"Cars page: Found {products.Count} products");

            // Load ProductCategories và Brands cho filter
            var categories = await _context.ProductCategories
                .Where(c => c.IsActive == true)
                .OrderBy(c => c.CategoryName)
                .ToListAsync();

            // Tạm thời bỏ Brands vì bảng ProductBrand có thể thiếu cột
            // var brands = await _context.ProductBrands
            //     .Where(b => b.IsActive == true)
            //     .OrderBy(b => b.BrandName)
            //     .ToListAsync();
            var brands = new List<ProductBrand>(); // Empty list tạm thời

            ViewBag.Products = products;
            ViewBag.Categories = categories;
            ViewBag.Brands = brands;
            ViewBag.SearchString = searchString;
            ViewBag.CategoryId = categoryId;
            ViewBag.BrandId = brandId;
            ViewBag.MinPrice = minPrice;
            ViewBag.MaxPrice = maxPrice;
            ViewBag.SortBy = sortBy;
            
            if (products.Count == 0)
            {
                ViewBag.Message = "Không tìm thấy xe nào. Vui lòng thử lại với bộ lọc khác.";
            }

            return View();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error loading cars page");
            ViewBag.Error = $"Lỗi khi tải dữ liệu: {ex.Message}";
            return View();
        }
    }

    public async Task<IActionResult> Blog(int? page)
    {
        try
        {
            int pageSize = 6;
            int pageNumber = page ?? 1;

            var blogs = await _context.Blogs
                .Include(b => b.BlogComments)
                .Where(b => b.IsPublished == true)
                .OrderByDescending(b => b.PostedDate ?? DateTime.MinValue)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            var totalBlogs = await _context.Blogs
                .Where(b => b.IsPublished == true)
                .CountAsync();

            var totalPages = (int)Math.Ceiling(totalBlogs / (double)pageSize);

            ViewBag.Blogs = blogs;
            ViewBag.CurrentPage = pageNumber;
            ViewBag.TotalPages = totalPages;
            ViewBag.TotalBlogs = totalBlogs;

            return View();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error loading blog page");
            ViewBag.Error = $"Lỗi khi tải dữ liệu: {ex.Message}";
            ViewBag.Blogs = new List<Blog>();
            ViewBag.CurrentPage = 1;
            ViewBag.TotalPages = 0;
            ViewBag.TotalBlogs = 0;
            return View();
        }
    }

    public async Task<IActionResult> BlogDetail(int id)
    {
        try
        {
            _logger.LogInformation("Loading blog detail for ID: {BlogId}", id);

            // First check if blog exists (even if not published)
            var blog = await _context.Blogs
                .Include(b => b.BlogComments)
                .FirstOrDefaultAsync(b => b.BlogID == id);

            if (blog == null)
            {
                _logger.LogWarning("Blog with ID {BlogId} not found", id);
                return NotFound();
            }

            // Check if published
            if (blog.IsPublished != true)
            {
                _logger.LogWarning("Blog with ID {BlogId} is not published", id);
                return NotFound();
            }

            // Filter comments to only approved ones
            if (blog.BlogComments != null)
            {
                blog.BlogComments = blog.BlogComments.Where(c => c.IsApproved == true).ToList();
            }

            // Lấy các blog liên quan (cùng category hoặc mới nhất)
            var relatedBlogs = await _context.Blogs
                .Where(b => b.IsPublished == true && b.BlogID != id)
                .OrderByDescending(b => b.PostedDate ?? DateTime.MinValue)
                .Take(3)
                .ToListAsync();

            ViewBag.RelatedBlogs = relatedBlogs;

            _logger.LogInformation("Successfully loaded blog: {BlogTitle}", blog.Title);
            return View(blog);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error loading blog detail for ID {BlogId}: {Error}", id, ex.Message);
            return NotFound();
        }
    }

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddComment(int blogId, string content)
    {
        try
        {
            // Check if user is authenticated
            if (!User.Identity?.IsAuthenticated ?? true)
            {
                return Json(new { success = false, message = "Vui lòng đăng nhập để bình luận.", requiresLogin = true });
            }

            // Validate content
            if (string.IsNullOrWhiteSpace(content))
            {
                return Json(new { success = false, message = "Vui lòng nhập nội dung bình luận." });
            }

            // Get customer ID from claims
            var customerIdClaim = User.FindFirstValue("CustomerID");
            if (string.IsNullOrEmpty(customerIdClaim) || !int.TryParse(customerIdClaim, out int customerId))
            {
                return Json(new { success = false, message = "Thông tin đăng nhập không hợp lệ.", requiresLogin = true });
            }

            // Get customer information
            var customer = await _context.Customers.FindAsync(customerId);
            if (customer == null)
            {
                return Json(new { success = false, message = "Không tìm thấy thông tin khách hàng.", requiresLogin = true });
            }

            // Check if customer is active
            if (customer.IsActive == false)
            {
                return Json(new { success = false, message = "Tài khoản của bạn đã bị khóa." });
            }

            // Check if blog exists and is published
            var blog = await _context.Blogs.FindAsync(blogId);
            if (blog == null || blog.IsPublished != true)
            {
                return Json(new { success = false, message = "Bài viết không tồn tại hoặc đã bị xóa." });
            }

            // Create comment
            var comment = new BlogComment
            {
                BlogID = blogId,
                Name = customer.FullName ?? "Khách hàng",
                Phone = customer.Phone,
                Email = customer.Email,
                Content = content.Trim(),
                CommentDate = DateTime.Now,
                IsApproved = true // Auto-approve comments
            };

            _context.BlogComments.Add(comment);
            
            // Log before save
            _logger.LogInformation("Attempting to save comment for blog {BlogId} by customer {CustomerId}. Content length: {ContentLength}", 
                blogId, customerId, content.Trim().Length);
            
            var savedCount = await _context.SaveChangesAsync();
            
            // Log after save
            _logger.LogInformation("SaveChangesAsync returned {SavedCount} for comment. CommentID: {CommentID}, BlogID: {BlogID}, Name: {Name}", 
                savedCount, comment.CommentID, comment.BlogID, comment.Name);

            if (savedCount > 0 && comment.CommentID > 0)
            {
                _logger.LogInformation("Comment added successfully for blog {BlogId} by customer {CustomerId}. CommentID: {CommentID}", 
                    blogId, customerId, comment.CommentID);
                return Json(new { success = true, message = "Bình luận của bạn đã được gửi thành công!", commentId = comment.CommentID });
            }
            else
            {
                _logger.LogWarning("Comment save may have failed. SavedCount: {SavedCount}, CommentID: {CommentID}", 
                    savedCount, comment.CommentID);
                return Json(new { success = false, message = "Có vấn đề khi lưu bình luận. Vui lòng thử lại." });
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error adding comment for blog {BlogId}", blogId);
            return Json(new { success = false, message = "Đã xảy ra lỗi khi gửi bình luận. Vui lòng thử lại." });
        }
    }

    [HttpGet]
    public IActionResult Contact()
    {
        return View(new Contact());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Contact(Contact model)
    {
        if (ModelState.IsValid)
        {
            try
            {
                model.SentDate = DateTime.Now;
                model.IsRead = false;
                _context.Contacts.Add(model);
                
                _logger.LogInformation("Saving contact message: Name={Name}, Email={Email}, Phone={Phone}, Subject={Subject}", 
                    model.Name, model.Email, model.Phone, model.Subject);
                
                var savedCount = await _context.SaveChangesAsync();
                
                if (savedCount > 0 && model.ContactID > 0)
                {
                    _logger.LogInformation("Contact message saved successfully: ContactID={ContactID}", model.ContactID);
                    TempData["SuccessMessage"] = "Cảm ơn bạn đã liên hệ! Chúng tôi sẽ phản hồi sớm nhất có thể.";
                    return RedirectToAction(nameof(Contact));
                }
                else
                {
                    _logger.LogWarning("Contact message may not have been saved. SavedCount={SavedCount}, ContactID={ContactID}", 
                        savedCount, model.ContactID);
                    ModelState.AddModelError("", "Có vấn đề khi lưu tin nhắn. Vui lòng thử lại.");
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error saving contact message: Name={Name}, Email={Email}, Exception: {ExceptionMessage}", 
                    model.Name, model.Email, ex.Message);
                ModelState.AddModelError("", "Đã xảy ra lỗi khi gửi tin nhắn. Vui lòng thử lại.");
            }
        }
        else
        {
            var errors = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).ToList();
            _logger.LogWarning("Contact form validation failed: {Errors}", string.Join(", ", errors));
        }
        
        return View(model);
    }

    // POST: Home/SubmitReview
    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SubmitReview(int productId, int rating, string? comment, string? customerName, string? customerEmail, string? customerPhone)
    {
        try
        {
            // Kiểm tra đăng nhập
            var customerIdClaim = User.FindFirstValue("CustomerID");
            if (string.IsNullOrEmpty(customerIdClaim) || !int.TryParse(customerIdClaim, out int customerId))
            {
                return Json(new { success = false, message = "Vui lòng đăng nhập để đánh giá." });
            }

            // Validate
            if (productId <= 0)
            {
                return Json(new { success = false, message = "Vui lòng chọn sản phẩm." });
            }

            if (rating < 1 || rating > 5)
            {
                return Json(new { success = false, message = "Đánh giá phải từ 1 đến 5 sao." });
            }

            // Kiểm tra sản phẩm có tồn tại không
            var product = await _context.Products.FindAsync(productId);
            if (product == null || product.IsActive == false)
            {
                return Json(new { success = false, message = "Sản phẩm không tồn tại." });
            }

            // Lấy thông tin customer
            var customer = await _context.Customers.FindAsync(customerId);
            if (customer == null)
            {
                return Json(new { success = false, message = "Không tìm thấy thông tin khách hàng." });
            }

            // Kiểm tra đã đánh giá chưa (dựa trên ProductID và Phone)
            var existingReview = await _context.ProductReviews
                .FirstOrDefaultAsync(r => r.ProductID == productId && r.Phone == customer.Phone);

            if (existingReview != null)
            {
                return Json(new { success = false, message = "Bạn đã đánh giá sản phẩm này rồi." });
            }

            // Tạo review mới
            var review = new ProductReview
            {
                ProductID = productId,
                CustomerName = customer.FullName,
                Phone = customer.Phone,
                Rating = rating,
                Comment = comment,
                ReviewDate = DateTime.Now,
                IsApproved = true // Tự động duyệt
            };

            _context.Add(review);
            await _context.SaveChangesAsync();

            return Json(new { success = true, message = "Cảm ơn bạn đã đánh giá! Đánh giá của bạn đã được gửi thành công." });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error submitting review");
            return Json(new { success = false, message = "Có lỗi xảy ra khi gửi đánh giá. Vui lòng thử lại." });
        }
    }

    public async Task<IActionResult> Detail(int id)
    {
        try
        {
            var product = await _context.Products
                .Include(p => p.ProductCategory)
                .Include(p => p.ProductReviews.Where(r => r.IsApproved == true))
                .FirstOrDefaultAsync(p => p.ProductID == id && p.IsActive == true);

            if (product == null)
            {
                return NotFound();
            }

            // Load BrandName cho product
            await LoadBrandNamesAsync(new List<Product> { product });

            // Tính toán thống kê đánh giá
            var approvedReviews = product.ProductReviews?.Where(r => r.IsApproved == true).ToList() ?? new List<ProductReview>();
            
            if (approvedReviews.Any())
            {
                // Tính số sao trung bình
                var averageRating = approvedReviews.Average(r => r.Rating);
                ViewBag.AverageRating = Math.Round((decimal)averageRating, 1);
                
                // Tổng số đánh giá
                ViewBag.TotalReviews = approvedReviews.Count;
                
                // Phân phối đánh giá theo số sao (1-5)
                var ratingDistribution = new Dictionary<int, int>();
                for (int i = 1; i <= 5; i++)
                {
                    ratingDistribution[i] = approvedReviews.Count(r => r.Rating == i);
                }
                ViewBag.RatingDistribution = ratingDistribution;
            }
            else
            {
                ViewBag.AverageRating = 0;
                ViewBag.TotalReviews = 0;
                ViewBag.RatingDistribution = new Dictionary<int, int> { { 1, 0 }, { 2, 0 }, { 3, 0 }, { 4, 0 }, { 5, 0 } };
            }

            // Lấy các sản phẩm liên quan (cùng Brand hoặc mới nhất)
            var relatedProducts = await _context.Products
                .Where(p => p.IsActive == true && p.ProductID != id)
                .Where(p => p.BrandID == product.BrandID || product.BrandID == null)
                .OrderByDescending(p => p.BrandID == product.BrandID)
                .ThenByDescending(p => p.ProductID)
                .Take(3)
                .ToListAsync();

            await LoadBrandNamesAsync(relatedProducts);
            ViewBag.RelatedProducts = relatedProducts;

            // Nếu đã đăng nhập, lấy thông tin customer và kiểm tra đã đánh giá chưa
            var customerIdClaim = User.FindFirstValue("CustomerID");
            if (!string.IsNullOrEmpty(customerIdClaim) && int.TryParse(customerIdClaim, out int customerId))
            {
                var customer = await _context.Customers.FindAsync(customerId);
                if (customer != null)
                {
                    ViewBag.CustomerName = customer.FullName;
                    ViewBag.CustomerEmail = customer.Email;
                    ViewBag.CustomerPhone = customer.Phone;
                    ViewBag.IsLoggedIn = true;
                    
                    // Kiểm tra đã đánh giá sản phẩm này chưa
                    var existingReview = await _context.ProductReviews
                        .FirstOrDefaultAsync(r => r.ProductID == id && r.Phone == customer.Phone);
                    ViewBag.HasReviewed = existingReview != null;
                }
            }
            else
            {
                ViewBag.IsLoggedIn = false;
                ViewBag.HasReviewed = false;
            }

            return View(product);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error loading product detail");
            return NotFound();
        }
    }

    public IActionResult Privacy()
    {
        return View();
    }

    public new IActionResult NotFound()
    {
        return View();
    }

    // Action mới để demo hiển thị ảnh từ database
    public async Task<IActionResult> ViewImages()
    {
        try
        {
            // Lấy tất cả sản phẩm kèm ảnh
            var products = await _context.Products
                .Where(p => p.IsActive == true)
                .OrderByDescending(p => p.ProductID)
                .Take(10) // Lấy 10 sản phẩm đầu tiên để demo
                .ToListAsync();

            await LoadBrandNamesAsync(products);

            // Lấy tất cả ảnh từ ProductImage để demo
            var allImages = await _context.ProductImages
                .Include(pi => pi.Product)
                .OrderBy(pi => pi.ProductID)
                .ThenBy(pi => pi.ImageOrder ?? 0)
                .ToListAsync();

            ViewBag.Products = products;
            ViewBag.AllImages = allImages;
            
            return View();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error loading images demo");
            ViewBag.Error = $"Lỗi khi tải dữ liệu: {ex.Message}";
            return View();
        }
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }

    // Helper method để load BrandName cho products
    private async Task LoadBrandNamesAsync(List<Product> products)
    {
        if (products == null || !products.Any()) return;

        try
        {
            var brandIds = products.Where(p => p.BrandID.HasValue).Select(p => p.BrandID.Value).Distinct().ToList();
            if (!brandIds.Any()) return;

            // Query BrandName từ database bằng raw SQL - query tất cả một lần
            var brandNames = new List<BrandInfo>();
            try
            {
                // Query tất cả brands một lần - validate brandIds trước để đảm bảo an toàn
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
                _logger.LogWarning(ex, "Error loading brands in batch, trying individual queries");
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
            _logger.LogError(ex, "Error in LoadBrandNamesAsync");
            // Không throw exception để products vẫn hiển thị được
        }
    }
}
