using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProductService.Data;
using ProductService.Entities;
using System.Security.Claims;

namespace ProductService.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class ProductsController : ControllerBase
    {
        private readonly ProductDbContext _db;

        public ProductsController(ProductDbContext db)
        {
            _db = db;
        }
        [Authorize]
        [HttpGet("Test")]
        public IActionResult Get()
        {
            var userId = User.FindFirst("sub")?.Value;
            var username = User.FindFirst("preferred_username")?.Value;

            var roles = User.FindAll(ClaimTypes.Role)
                .Select(x => x.Value)
                .ToList();

            return Ok(new
            {
                Message = "You are authenticated!",
                UserId = userId,
                Username = username,
                Roles = roles
            });
        }
        [Authorize(Roles = "Admin")]
        [HttpGet("admin")]
        public IActionResult AdminOnly()
        {
            return Ok("Welcome Admin!");
        }
        [HttpGet]
        [Authorize(Policy = "ProductRead")]
        public IActionResult GetAll()
        {
            var products = _db.Products.ToList();

            return Ok(products);
        }

        [HttpGet("{id}")]
        [Authorize(Policy = "ProductRead")]
        public IActionResult GetById(int id)
        {
            var product = _db.Products.FirstOrDefault(x => x.Id == id);
            if (product == null)
                return NotFound();

            return Ok(product);
        }
        [Authorize(Roles = "Admin")]
        [HttpPost]
        public IActionResult Create(Product product)
        {
            _db.Products.Add(product);

            _db.SaveChanges();

            return CreatedAtAction(
                nameof(GetById),
                new { id = product.Id },
                product);
        }
    }
}
