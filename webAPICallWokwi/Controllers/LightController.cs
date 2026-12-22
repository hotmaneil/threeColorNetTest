using Microsoft.AspNetCore.Mvc;
using webAPICallWokwi.Models;

namespace webAPICallWokwi.Controllers
{
	[ApiController]
	[Route("api/light")]
	public class LightController(LightState lights) : ControllerBase
	{
		[HttpGet("state")]
		[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
		public async Task<ActionResult<responseModel>> GetState()
		{
			return Ok(new responseModel
			{
				sendSuccess = true,
				currentLight = await lights.ReadAsync(),
				message = "燈號讀取成功"
			});
		}

		/// <summary>
		/// 驗證並設定三色燈狀態
		/// </summary>
		/// <param name="model"></param>
		/// <returns></returns>
		[HttpPut("SetThisLight")]
		[LightInputValidation]
		public async Task<ActionResult<responseModel>> SetLight([FromBody] InputModel model)
		{
			string? state = model.light?.Trim().ToLowerInvariant();
			if (state is null || !Enum.IsDefined(typeof(Enums.colorEnum), state))
			{
				return BadRequest(new responseModel
				{
					sendSuccess = false,
					currentLight = lights.ActiveLight,
					message = "燈號設定失敗",
					errorMessage = "light 必須是 red、yellow、green 或 off。"
				});
			}

			await lights.SetAsync(state);
			return Ok(new responseModel
			{
				sendSuccess = true,
				currentLight = state,
				message = "燈號設定成功"
			});
		}
	}
}
