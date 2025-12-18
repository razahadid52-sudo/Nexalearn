using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Nexalearn.Data;
using Nexalearn.Models;
using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;

namespace Nexalearn.Controllers;

public class CoursesController : Controller
{
    private readonly ApplicationDbContext _db;
    public CoursesController(ApplicationDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<IActionResult> Index(int? categoryId)
    {
        try
        {
            var query = _db.Courses.Include(c => c.Category).AsQueryable();
            var categories = await _db.Categories.OrderBy(c => c.Name).ToListAsync();

            if (categoryId.HasValue && categoryId.Value > 0)
            {
                query = query.Where(c => c.CategoryId == categoryId.Value);
                ViewBag.SelectedCategoryId = categoryId.Value;
            }

            ViewBag.Categories = categories;
            var courses = await query.ToListAsync();
            return View(courses);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Courses] Index failed: {ex.Message}");
            // Fail silently for users; show empty list without alarming message
            return View(new List<Course>());
        }
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var course = await _db.Courses.Include(c => c.Category)
            .FirstOrDefaultAsync(c => c.CourseId == id);
        if (course == null) return NotFound();
        if (User?.Identity?.IsAuthenticated ?? false)
        {
            var uidStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (int.TryParse(uidStr, out var uid))
            {
                ViewBag.Enrolled = await _db.Enrollments.AnyAsync(e => e.CourseId == id && e.UserId == uid);
            }
        }
        return View(course);
    }

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Enroll(int id)
    {
        var course = await _db.Courses.FindAsync(id);
        if (course == null)
        {
            TempData["Error"] = "Course not found.";
            return RedirectToAction("Index");
        }

        var uidStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(uidStr, out var uid))
        {
            TempData["Error"] = "Unable to identify user.";
            return RedirectToAction("Details", new { id });
        }

        var exists = await _db.Enrollments.AnyAsync(e => e.CourseId == id && e.UserId == uid);
        if (!exists)
        {
            _db.Enrollments.Add(new Enrollment { CourseId = id, UserId = uid });
            await _db.SaveChangesAsync();
            TempData["Success"] = "Enrolled successfully!";
        }
        else
        {
            TempData["Success"] = "Already enrolled.";
        }
        return RedirectToAction("Details", new { id });
    }
}

