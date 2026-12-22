using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using webAPICallWokwi.Models;

namespace webAPICallWokwi.Controllers;

internal sealed class LightInputValidationAttribute : ActionFilterAttribute
{
	// Run before ApiController returns its default validation error.
	public LightInputValidationAttribute() => Order = -3000;

	public override void OnActionExecuting(ActionExecutingContext context)
	{
		if (context.ModelState.IsValid) return;

		var lights = context.HttpContext.RequestServices.GetRequiredService<LightState>();
		context.Result = new BadRequestObjectResult(new responseModel
		{
			sendSuccess = false,
			currentLight = lights.ActiveLight,
			message = "燈號設定失敗",
			errorMessage = "請提供包含 light 的有效 JSON 物件。"
		});
	}
}
