using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Nexalearn.Data;
using Nexalearn.Models;

namespace Nexalearn.Controllers
{
    [Authorize(Roles = "Admin")]
    public class AdminController : Controller
    {
        private readonly ApplicationDbContext _db;
        public AdminController(ApplicationDbContext db) => _db = db;

        // Dashboard overview
        [HttpGet]
        public async Task<IActionResult> Dashboard()
        {
            var model = new
            {
                Categories = await _db.Categories.OrderBy(c => c.Name).ToListAsync(),
                Courses = await _db.Courses.Include(c => c.Category).OrderBy(c => c.Name).ToListAsync()
            };
            return Ok(model); // Replace with a View later
        }

        // Category CRUD
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateCategory([FromForm] Category category)
        {
            if (!ModelState.IsValid) return BadRequest(ModelState);
            _db.Categories.Add(category);
            await _db.SaveChangesAsync();
            return Ok(category);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> EditCategory([FromForm] Category category)
        {
            if (!ModelState.IsValid) return BadRequest(ModelState);
            var existing = await _db.Categories.FindAsync(category.CategoryId);
            if (existing == null) return NotFound();
            existing.Name = category.Name;
            await _db.SaveChangesAsync();
            return Ok(existing);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteCategory(int id)
        {
            var existing = await _db.Categories.FindAsync(id);
            if (existing == null) return NotFound();
            _db.Categories.Remove(existing);
            await _db.SaveChangesAsync();
            return Ok();
        }

        // Course CRUD
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateCourse([FromForm] Course course)
        {
            if (!ModelState.IsValid) return BadRequest(ModelState);
            var categoryExists = await _db.Categories.AnyAsync(c => c.CategoryId == course.CategoryId);
            if (!categoryExists)
            {
                ModelState.AddModelError(nameof(course.CategoryId), "Invalid category.");
                return BadRequest(ModelState);
            }
            _db.Courses.Add(course);
            await _db.SaveChangesAsync();
            return Ok(course);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IAction<IActionResult> EditCourse([FromForm] Course course)
        {
            if (!ModelState.IsValid) return BadRequest(ModelState);
            var existing = await _db.Courses.FindAsync(course.CourseId);
            if (existing == null) return NotFound();
            existing.Name = course.Name;
            existing.Description = course.Description;
            existing.Price = course.Price;
            existing.CategoryId = course.CategoryId;
            await _db.SaveChangesAsync();
            return Ok(existing);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteCourse(int id)
        {
            var existing = await _db.Courses.FindAsync(id);
            if (existing == null) return NotFound();
            _db.Courses.Remove(existing);
            await _db.SaveChangesAsync();
            return Ok();
        }
    }
}