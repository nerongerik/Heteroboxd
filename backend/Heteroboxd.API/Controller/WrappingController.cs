using Heteroboxd.API.Service;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Heteroboxd.API.Controller
{
    [ApiController]
    [Route("api/wrapped")]
    public class WrappingController(IWrappingService service, ILogger<WrappingController> logger) : ControllerBase
    {
        [HttpGet("{userName}")]
        [AllowAnonymous]
        public async Task<IActionResult> Get(string userName, [FromQuery] int year = 2026, CancellationToken cancellationToken = default)
        {
            if (year < 1 || year > 9999) return BadRequest();
            try
            {
                var result = await service.Get(userName, year, cancellationToken);
                return result == null ? NotFound() : Ok(result);
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Failed to load wrapping for {UserName} in {Year}", userName, year);
                return StatusCode(500);
            }
        }
    }
}
