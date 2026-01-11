using System;
using System.Collections.Generic;
using BIKE.Models;
using Microsoft.EntityFrameworkCore;

namespace BIKE.Data;

public partial class ApplicationDbContext : DbContext
{
    public ApplicationDbContext()
    {
    }

    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public virtual DbSet<Role> Roles { get; set; }
    public virtual DbSet<Account> Accounts { get; set; }
    public virtual DbSet<Customer> Customers { get; set; }
    public virtual DbSet<Category> Categories { get; set; }
    public virtual DbSet<ProductCategory> ProductCategories { get; set; }
    public virtual DbSet<ProductBrand> ProductBrands { get; set; }
    public virtual DbSet<OrderStatus> OrderStatuses { get; set; }
    public virtual DbSet<Product> Products { get; set; }
    public virtual DbSet<ProductImage> ProductImages { get; set; }
    public virtual DbSet<Order> Orders { get; set; }
    public virtual DbSet<OrderDetail> OrderDetails { get; set; }
    public virtual DbSet<Payment> Payments { get; set; }
    public virtual DbSet<PaymentMethod> PaymentMethods { get; set; }
    public virtual DbSet<ProductReview> ProductReviews { get; set; }
    public virtual DbSet<Blog> Blogs { get; set; }
    public virtual DbSet<BlogComment> BlogComments { get; set; }
    public virtual DbSet<Contact> Contacts { get; set; }
    public virtual DbSet<Menu> Menus { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Role
        modelBuilder.Entity<Role>(entity =>
        {
            entity.HasKey(e => e.RoleID);
            entity.Property(e => e.RoleName).HasMaxLength(50);
            entity.Property(e => e.Description).HasMaxLength(250);
        });

        // Account
        modelBuilder.Entity<Account>(entity =>
        {
            entity.HasKey(e => e.AccountID);
            entity.Property(e => e.Username).HasMaxLength(50);
            entity.Property(e => e.PasswordHash).HasMaxLength(100);
            entity.Property(e => e.FullName).HasMaxLength(100);
            entity.Property(e => e.Phone).HasMaxLength(20);
            entity.Property(e => e.Email).HasMaxLength(100);
            entity.Property(e => e.IsActive).HasDefaultValue(true);
            // Properties not in database
            entity.Ignore(e => e.Customer);
            entity.Ignore(e => e.Blogs);
            entity.Ignore(e => e.BlogComments);
            entity.Ignore(e => e.ContactReplies);
            entity.Ignore(e => e.OrdersAsAdmin);
            entity.HasOne(d => d.Role).WithMany(p => p.Accounts)
                .HasForeignKey(d => d.RoleID)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // Customer - Standalone table, no relationship with Account
        modelBuilder.Entity<Customer>(entity =>
        {
            entity.HasKey(e => e.CustomerID);
            entity.Property(e => e.FullName).HasMaxLength(150);
            entity.Property(e => e.Phone).HasMaxLength(20);
            entity.Property(e => e.Email).HasMaxLength(150);
            entity.Property(e => e.IdentityCard).HasMaxLength(50);
            entity.Property(e => e.DriverLicenseNumber).HasMaxLength(50);
            entity.Property(e => e.Address).HasMaxLength(250);
            entity.Property(e => e.Username).HasMaxLength(50);
            entity.Property(e => e.Password).HasMaxLength(100);
            entity.Property(e => e.RegisterDate).HasDefaultValueSql("(getdate())");
            entity.Property(e => e.IsActive).HasDefaultValue(true);
            // Properties not in database
            entity.Ignore(e => e.AccountID);
            entity.Ignore(e => e.Account);
            entity.Ignore(e => e.ProductReviews);
        });

        // Category
        modelBuilder.Entity<Category>(entity =>
        {
            entity.HasKey(e => e.CategoryID);
            entity.Property(e => e.CategoryName).HasMaxLength(150);
            entity.Property(e => e.Alias).HasMaxLength(150);
            entity.Property(e => e.Description).HasColumnType("nvarchar(max)");
            entity.Property(e => e.SeoTitle).HasMaxLength(250);
            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(getdate())");
            entity.Property(e => e.IsActive).HasDefaultValue(true);
        });

        // ProductCategory
        modelBuilder.Entity<ProductCategory>(entity =>
        {
            entity.HasKey(e => e.ProductCategoryID);
            entity.Property(e => e.ProductCategoryID).HasColumnName("ProductCategoryId");
            entity.Property(e => e.CategoryName).HasMaxLength(150);
            entity.Property(e => e.Alias).HasMaxLength(150);
            entity.Property(e => e.Description).HasColumnType("nvarchar(max)");
            entity.Property(e => e.Icon).HasMaxLength(250);
            entity.Property(e => e.CreatedDate).HasDefaultValueSql("(getdate())");
            entity.Property(e => e.IsActive).HasDefaultValue(true);
        });

        // ProductBrand - Map các cột có trong database
        modelBuilder.Entity<ProductBrand>(entity =>
        {
            entity.HasKey(e => e.BrandID);
            entity.Property(e => e.BrandName).HasColumnName("Title").HasMaxLength(150);
            entity.Property(e => e.Alias).HasMaxLength(150);
            entity.Property(e => e.IsActive).HasDefaultValue(true);
            // Ignore các properties không có trong database
            entity.Ignore(e => e.Description);
            entity.Ignore(e => e.Logo);
            entity.Ignore(e => e.Position);
            entity.Ignore(e => e.SeoTitle);
            entity.Ignore(e => e.CreatedDate);
        });

        // OrderStatus
        modelBuilder.Entity<OrderStatus>(entity =>
        {
            entity.HasKey(e => e.StatusID);
            entity.Property(e => e.StatusName).HasMaxLength(50);
            entity.Property(e => e.Description).HasMaxLength(250);
            // Properties not in database
            entity.Ignore(e => e.IsActive);
            entity.Ignore(e => e.Products);
        });

        // Product
        modelBuilder.Entity<Product>(entity =>
        {
            entity.HasKey(e => e.ProductID);
            entity.Property(e => e.ProductName).HasMaxLength(250);
            entity.Property(e => e.Alias).HasMaxLength(250);
            entity.Property(e => e.LicensePlate).HasMaxLength(50);
            entity.Property(e => e.Image).HasMaxLength(500);
            entity.Property(e => e.Description).HasColumnType("nvarchar(max)");
            entity.Property(e => e.Detail).HasColumnType("nvarchar(max)");
            entity.Property(e => e.PricePerDay).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.Deposit).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.Quantity).HasDefaultValue(1);
            entity.Property(e => e.IsHome).HasDefaultValue(false);
            entity.Property(e => e.IsActive).HasDefaultValue(true);
            entity.Property(e => e.Status).HasMaxLength(50);
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("(getdate())");
            entity.Property(e => e.ProductCategoryID).HasColumnName("ProductCategoryId");
            entity.Property(e => e.Color).HasMaxLength(50);
            // Properties not in database
            entity.Ignore(e => e.StatusID);
            entity.Ignore(e => e.StatusNavigation);
            entity.HasOne(d => d.ProductCategory).WithMany(p => p.Products)
                .HasForeignKey(d => d.ProductCategoryID)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(d => d.Brand).WithMany(p => p.Products)
                .HasForeignKey(d => d.BrandID)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // ProductImage
        modelBuilder.Entity<ProductImage>(entity =>
        {
            entity.HasKey(e => e.ProductImageID);
            entity.Property(e => e.ImageUrl).HasMaxLength(500);
            entity.Property(e => e.ImageOrder).HasDefaultValue(0);
            entity.Property(e => e.IsPrimary).HasDefaultValue(false);
            entity.HasOne(d => d.Product).WithMany(p => p.ProductImages)
                .HasForeignKey(d => d.ProductID)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // Order
        modelBuilder.Entity<Order>(entity =>
        {
            entity.HasKey(e => e.OrderID);
            entity.Property(e => e.OrderCode).HasMaxLength(50);
            entity.Property(e => e.CustomerName).HasMaxLength(150);
            entity.Property(e => e.Phone).HasMaxLength(20);
            entity.Property(e => e.Address).HasMaxLength(250);
            entity.Property(e => e.TotalAmount).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.DepositAmount).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.Quantity).HasDefaultValue(1);
            entity.Property(e => e.PaymentStatus).HasDefaultValue(0);
            entity.Property(e => e.OrderDate).HasDefaultValueSql("(getdate())");
            entity.Property(e => e.Note).HasColumnType("nvarchar(max)");
            // Properties not in database
            entity.Ignore(e => e.AdminID);
            entity.Ignore(e => e.ActualReturnDate);
            entity.Ignore(e => e.CancelledDate);
            entity.Ignore(e => e.CancelledReason);
            entity.Ignore(e => e.AdminAccount);
            entity.Ignore(e => e.ProductReviews);
            entity.HasOne(d => d.Customer).WithMany(p => p.Orders)
                .HasForeignKey(d => d.CustomerID)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(d => d.OrderStatus).WithMany(p => p.Orders)
                .HasForeignKey(d => d.OrderStatusID)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // OrderDetail
        modelBuilder.Entity<OrderDetail>(entity =>
        {
            entity.HasKey(e => e.OrderDetailID);
            entity.Property(e => e.UnitPrice).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.Quantity).HasDefaultValue(1);
            // Properties not in database
            entity.Ignore(e => e.Subtotal);
            entity.Ignore(e => e.StartDate);
            entity.Ignore(e => e.EndDate);
            entity.Ignore(e => e.ActualReturnDate);
            entity.Ignore(e => e.Days);
            entity.Ignore(e => e.LateFee);
            entity.Ignore(e => e.ReturnCondition);
            entity.Ignore(e => e.Note);
            entity.HasOne(d => d.Order).WithMany(p => p.OrderDetails)
                .HasForeignKey(d => d.OrderID)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(d => d.Product).WithMany(p => p.OrderDetails)
                .HasForeignKey(d => d.ProductID)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // PaymentMethod
        modelBuilder.Entity<PaymentMethod>(entity =>
        {
            entity.HasKey(e => e.PaymentMethodID);
            entity.Property(e => e.PaymentMethodName).HasMaxLength(50);
            entity.Property(e => e.Description).HasMaxLength(250);
            entity.Property(e => e.IsActive).HasDefaultValue(true);
        });

        // Payment
        modelBuilder.Entity<Payment>(entity =>
        {
            entity.HasKey(e => e.PaymentID);
            entity.Property(e => e.Amount).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.TransactionCode).HasMaxLength(50);
            entity.Property(e => e.PaymentDate).HasDefaultValueSql("(getdate())");
            entity.Property(e => e.Note).HasColumnType("nvarchar(max)");
            entity.Property(e => e.Status).HasDefaultValue(true);
            entity.HasOne(d => d.Order).WithMany(p => p.Payments)
                .HasForeignKey(d => d.OrderID)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(d => d.PaymentMethod).WithMany(p => p.Payments)
                .HasForeignKey(d => d.PaymentMethodId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // ProductReview
        modelBuilder.Entity<ProductReview>(entity =>
        {
            entity.HasKey(e => e.ReviewID);
            entity.Property(e => e.CustomerName).HasMaxLength(150);
            entity.Property(e => e.Phone).HasMaxLength(20);
            entity.Property(e => e.Comment).HasColumnType("nvarchar(max)");
            entity.Property(e => e.Rating).IsRequired();
            entity.Property(e => e.ReviewDate).HasDefaultValueSql("(getdate())");
            entity.Property(e => e.IsApproved).HasDefaultValue(true);
            // Properties not in database
            entity.Ignore(e => e.CustomerID);
            entity.Ignore(e => e.OrderID);
            entity.Ignore(e => e.Customer);
            entity.Ignore(e => e.Order);
            entity.HasOne(d => d.Product).WithMany(p => p.ProductReviews)
                .HasForeignKey(d => d.ProductID)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // Blog
        modelBuilder.Entity<Blog>(entity =>
        {
            entity.HasKey(e => e.BlogID);
            entity.Property(e => e.Title).HasMaxLength(250);
            entity.Property(e => e.Slug).HasMaxLength(250);
            entity.Property(e => e.Summary).HasColumnType("nvarchar(max)");
            entity.Property(e => e.Content).HasColumnType("nvarchar(max)");
            entity.Property(e => e.Thumbnail).HasMaxLength(500);
            entity.Property(e => e.SeoTitle).HasMaxLength(250);
            entity.Property(e => e.PostedDate).HasDefaultValueSql("(getdate())");
            entity.Property(e => e.IsPublished).HasDefaultValue(true);
            // AuthorID and AuthorAccount are NotMapped - no relationship in database
            entity.Ignore(e => e.AuthorID);
            entity.Ignore(e => e.AuthorAccount);
            entity.HasOne(d => d.Category).WithMany(p => p.Blogs)
                .HasForeignKey(d => d.CategoryID)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // BlogComment
        modelBuilder.Entity<BlogComment>(entity =>
        {
            entity.HasKey(e => e.CommentID);
            entity.Property(e => e.CommentID).ValueGeneratedOnAdd(); // Ensure CommentID is auto-generated
            entity.Property(e => e.Name).HasMaxLength(150);
            entity.Property(e => e.Phone).HasMaxLength(20);
            entity.Property(e => e.Email).HasMaxLength(150);
            entity.Property(e => e.Content).HasColumnType("nvarchar(max)");
            entity.Property(e => e.CommentDate).HasDefaultValueSql("(getdate())");
            entity.Property(e => e.IsApproved).HasDefaultValue(false);
            entity.HasOne(d => d.Blog).WithMany(p => p.BlogComments)
                .HasForeignKey(d => d.BlogID)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // Contact
        modelBuilder.Entity<Contact>(entity =>
        {
            entity.HasKey(e => e.ContactID);
            entity.Property(e => e.Name).HasMaxLength(150);
            entity.Property(e => e.Phone).HasMaxLength(20);
            entity.Property(e => e.Email).HasMaxLength(150);
            entity.Property(e => e.Message).HasColumnType("nvarchar(max)");
            entity.Property(e => e.SentDate).HasDefaultValueSql("(getdate())");
            entity.Property(e => e.IsRead).HasDefaultValue(false);
        });

        // Menu
        modelBuilder.Entity<Menu>(entity =>
        {
            entity.HasKey(e => e.MenuID);
            entity.Property(e => e.MenuName).HasMaxLength(150);
            entity.Property(e => e.MenuUrl).HasMaxLength(150);
            entity.Property(e => e.DisplayOrder).HasDefaultValue(0);
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("(getdate())");
            entity.Property(e => e.IsActive).HasDefaultValue(true);
            entity.HasOne(d => d.ParentMenu).WithMany(p => p.SubMenus)
                .HasForeignKey(d => d.ParentMenuID)
                .OnDelete(DeleteBehavior.NoAction);
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
