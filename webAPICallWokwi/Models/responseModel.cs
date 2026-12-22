namespace webAPICallWokwi.Models
{
	/// <summary>
	/// 回應資料模型
	/// </summary>
	public class responseModel
	{
		public bool sendSuccess { get; set; }

		public string currentLight { get; set; } = string.Empty;

		public string message { get; set; } = string.Empty;

		public string? errorMessage { get; set; }
	}
}
