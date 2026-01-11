using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using BIKE.Data;
using BIKE.Models;
using X.PagedList;
using X.PagedList.Mvc.Core;

namespace BIKE.Areas.Admin.Controllers
{
    [Area("Admin")]
    public class BlogController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly ILogger<BlogController> _logger;

        public BlogController(ApplicationDbContext context, ILogger<BlogController> logger)
        {
            _context = context;
            _logger = logger;
        }

        // GET: Admin/Blog
        public async Task<IActionResult> Index(int? page, string? searchString)
        {
            int pageSize = 10;
            int pageNumber = page ?? 1;

            var blogs = _context.Blogs
                .AsQueryable();

            if (!string.IsNullOrEmpty(searchString))
            {
                blogs = blogs.Where(b => 
                    b.Title.Contains(searchString) ||
                    (b.Content != null && b.Content.Contains(searchString)));
            }

            blogs = blogs.OrderByDescending(b => b.PostedDate);

            var allBlogs = await blogs.ToListAsync();
            var pagedBlogs = allBlogs.Skip((pageNumber - 1) * pageSize).Take(pageSize).ToList();
            var pagedList = new StaticPagedList<Blog>(pagedBlogs, pageNumber, pageSize, allBlogs.Count);
            
            ViewBag.SearchString = searchString;
            return View(pagedList);
        }

        // GET: Admin/Blog/Create
        public IActionResult Create()
        {
            // Get current admin account ID
            var accountIdClaim = User.FindFirst("AccountID");
            if (accountIdClaim == null || !int.TryParse(accountIdClaim.Value, out int accountId))
            {
                TempData["ErrorMessage"] = "Không tìm thấy thông tin tài khoản.";
                return RedirectToAction(nameof(Index));
            }

            ViewBag.AuthorID = accountId;
            return View();
        }

        // POST: Admin/Blog/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Blog blog)
        {
            // Get current admin account ID
            var accountIdClaim = User.FindFirst("AccountID");
            if (accountIdClaim == null || !int.TryParse(accountIdClaim.Value, out int accountId))
            {
                TempData["ErrorMessage"] = "Không tìm thấy thông tin tài khoản.";
                return RedirectToAction(nameof(Index));
            }

            if (ModelState.IsValid)
            {
                blog.AuthorID = accountId;
                blog.PostedDate = DateTime.Now;
                // Views property is ignored in database mapping, skip setting
                if (string.IsNullOrEmpty(blog.Slug))
                {
                    blog.Slug = blog.Title.ToLower().Replace(" ", "-");
                }
                _context.Add(blog);
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = "Đã tạo bài viết thành công.";
                return RedirectToAction(nameof(Index));
            }
            ViewBag.AuthorID = accountId;
            return View(blog);
        }

        // GET: Admin/Blog/Edit/5
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var blog = await _context.Blogs.FindAsync(id);
            if (blog == null)
            {
                return NotFound();
            }
            return View(blog);
        }

        // POST: Admin/Blog/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, Blog blog)
        {
            if (id != blog.BlogID)
            {
                return NotFound();
            }

            if (ModelState.IsValid)
            {
                try
                {
                    // UpdatedAt property is ignored in database mapping, skip setting
                    if (string.IsNullOrEmpty(blog.Slug))
                    {
                        blog.Slug = blog.Title.ToLower().Replace(" ", "-");
                    }
                    _context.Update(blog);
                    await _context.SaveChangesAsync();
                    TempData["SuccessMessage"] = "Đã cập nhật bài viết thành công.";
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!BlogExists(blog.BlogID))
                    {
                        return NotFound();
                    }
                    throw;
                }
                return RedirectToAction(nameof(Index));
            }
            return View(blog);
        }

        // POST: Admin/Blog/Delete/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var blog = await _context.Blogs.FindAsync(id);
            if (blog != null)
            {
                _context.Blogs.Remove(blog);
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = "Đã xóa bài viết thành công.";
            }
            return RedirectToAction(nameof(Index));
        }

        private bool BlogExists(int id)
        {
            return _context.Blogs.Any(e => e.BlogID == id);
        }
    }
}

