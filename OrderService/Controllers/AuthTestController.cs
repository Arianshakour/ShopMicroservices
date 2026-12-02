using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace OrderService.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AuthTestController : ControllerBase
    {
        [Authorize]
        [HttpGet]
        public IActionResult Get()
        {
            var roles = User.FindAll(ClaimTypes.Role)
            .Select(x => x.Value)
            .ToList();

            return Ok(new
            {
                Message = "You are authenticated!",
                UserId = User.FindFirst("sub")?.Value,
                Roles = roles,
                user = User.FindFirst("preferred_username")?.Value
            });

            //baraye Test va didan Details
            //return Ok(new
            //{
            //    RealmAccess = User.FindFirst("realm_access")?.Value,

            //    Roles = User.FindAll(ClaimTypes.Role)
            //    .Select(x => x.Value)
            //    .ToList(),

            //    AllClaims = User.Claims.Select(x => new
            //    {
            //        x.Type,
            //        x.Value
            //    }).ToList()
            //});
        }
        [Authorize(Roles = "Admin")]
        [HttpGet("admin")]
        public IActionResult AdminOnly()
        {
            return Ok("Welcome Admin!");
        }
    }
}
