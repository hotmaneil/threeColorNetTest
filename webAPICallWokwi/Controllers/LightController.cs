using Microsoft.AspNetCore.Mvc;

namespace webAPICallWokwi.Controllers
{
	[ApiController]
	[Route("api/light")]
	public class LightController : ControllerBase
	{
		private static string _activeLight = "off";

		[HttpGet("state")]
		[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
		public ContentResult GetState()
		{
			return Content(Volatile.Read(ref _activeLight), "text/plain");
		}

		[HttpPut("green")]
		public IActionResult Green()
		{
			return SetLight("green");
		}

		[HttpPut("yellow")]
		public IActionResult Yellow()
		{
			return SetLight("yellow");
		}

		[HttpPut("red")]
		public IActionResult Red()
		{
			return SetLight("red");
		}

		[HttpPut("off")]
		public IActionResult Off()
		{
			return SetLight("off");
		}

		private IActionResult SetLight(string state)
		{
			Volatile.Write(ref _activeLight, state);
			return Ok(new { state });
		}
	}
}
