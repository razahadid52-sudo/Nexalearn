using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Nexalearn.Data;
using Nexalearn.Models;

namespace Nexalearn.Controllers;

[Authorize(Roles = "Admin")]
public class AdminController : Controller
{
    private readonly ApplicationDbContext _db;
    public AdminController(ApplicationDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<IActionResult> Dashboard()
    {
        var categories = await _db.Categories.AsNoTracking().ToListAsync();
        var courses = await _db.Courses.Include(c => c.Category).AsNoTracking().ToListAsync();
        var users = await _db.Users.Include(u => u.Role).AsNoTracking().OrderBy(u => u.Name).ToListAsync();
        var roles = await _db.Roles.AsNoTracking().ToListAsync();
        ViewBag.Categories = categories;
        ViewBag.Users = users;
        ViewBag.Roles = roles;
        return View(courses);
    }

    // Categories CRUD
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateCategory([FromForm] Category category)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "Invalid category data.";
            return RedirectToAction("Dashboard");
        }
        _db.Categories.Add(category);
        await _db.SaveChangesAsync();
        TempData["Success"] = "Category created.";
        return RedirectToAction("Dashboard");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditCategory(int id, [FromForm] Category updated)
    {
        var category = await _db.Categories.FindAsync(id);
        if (category == null)
        {
            TempData["Error"] = "Category not found.";
            return RedirectToAction("Dashboard");
        }
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "Invalid data.";
            return RedirectToAction("Dashboard");
        }
        category.Name = updated.Name;
        await _db.SaveChangesAsync();
        TempData["Success"] = "Category updated.";
        return RedirectToAction("Dashboard");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteCategory(int id)
    {
        var category = await _db.Categories.FindAsync(id);
        if (category != null)
        {
            _db.Categories.Remove(category);
            await _db.SaveChangesAsync();
            TempData["Success"] = "Category deleted.";
        }
        else
        {
            TempData["Error"] = "Category not found.";
        }
        return RedirectToAction("Dashboard");
    }

    // Courses CRUD
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateCourse([FromForm] Course course)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "Invalid course data.";
            return RedirectToAction("Dashboard");
        }
        _db.Courses.Add(course);
        await _db.SaveChangesAsync();
        TempData["Success"] = "Course created.";
        return RedirectToAction("Dashboard");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditCourse(int id, [FromForm] Course updated)
    {
        var course = await _db.Courses.FindAsync(id);
        if (course == null)
        {
            TempData["Error"] = "Course not found.";
            return RedirectToAction("Dashboard");
        }
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "Invalid data.";
            return RedirectToAction("Dashboard");
        }
        course.Name = updated.Name;
        course.Description = updated.Description;
        course.Price = updated.Price;
        course.ImageUrl = updated.ImageUrl;
        course.CategoryId = updated.CategoryId;
        await _db.SaveChangesAsync();
        TempData["Success"] = "Course updated.";
        return RedirectToAction("Dashboard");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteCourse(int id)
    {
        var course = await _db.Courses.FindAsync(id);
        if (course != null)
        {
            _db.Courses.Remove(course);
            await _db.SaveChangesAsync();
            TempData["Success"] = "Course deleted.";
        }
        else
        {
            TempData["Error"] = "Course not found.";
        }
        return RedirectToAction("Dashboard");
    }

    // Users management
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateUser([FromForm] User user, [FromForm] string password)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "Invalid user data.";
            return RedirectToAction("Dashboard");
        }

        // unique email check
        var exists = await _db.Users.AnyAsync(u => u.Email == user.Email);
        if (exists)
        {
            TempData["Error"] = "Email already registered.";
            return RedirectToAction("Dashboard");
        }

        user.PasswordHash = HashPassword(password);
        _db.Users.Add(user);
        await _db.SaveChangesAsync();
        TempData["Success"] = "User created.";
        return RedirectToAction("Dashboard");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditUser(int id, [FromForm] User updated, [FromForm] string? newPassword)
    {
        var user = await _db.Users.FindAsync(id);
        if (user == null)
        {
            TempData["Error"] = "User not found.";
            return RedirectToAction("Dashboard");
        }
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "Invalid data.";
            return RedirectToAction("Dashboard");
        }
        user.Name = updated.Name;
        user.Email = updated.Email;
        user.Address = updated.Address;
        user.PostalCode = updated.PostalCode;
        user.RoleId = updated.RoleId;
        if (!string.IsNullOrWhiteSpace(newPassword))
        {
            user.PasswordHash = HashPassword(newPassword);
        }
        await _db.SaveChangesAsync();
        TempData["Success"] = "User updated.";
        return RedirectToAction("Dashboard");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteUser(int id)
    {
        var user = await _db.Users.FindAsync(id);
        if (user != null)
        {
            _db.Users.Remove(user);
            await _db.SaveChangesAsync();
            TempData["Success"] = "User deleted.";
        }
        else
        {
            TempData["Error"] = "User not found.";
        }
        return RedirectToAction("Dashboard");
    }

    private static string HashPassword(string password)
    {
        using var sha256 = System.Security.Cryptography.SHA256.Create();
        var bytes = sha256.ComputeHash(System.Text.Encoding.UTF8.GetBytes(password));
        return Convert.ToHexString(bytes);
    }
}
