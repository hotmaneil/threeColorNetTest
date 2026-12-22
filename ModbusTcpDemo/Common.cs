using NModbus;
using System.Net.Http.Json;
using System.Net.Sockets;

namespace ModbusTcpDemo
{
	internal class Common
	{
		const string deviceIp = "127.0.0.1";
		const int port = 1502;
		const byte unitId = 1;
		const ushort firstCoil = 0;
		const ushort coilCount = 3;

		/// <summary>
		/// 讀取燈號
		/// </summary>
		public async Task ReadLights()
		{
			try
			{
				using var tcpClient = new TcpClient
				{
					ReceiveTimeout = 2000,
					SendTimeout = 2000
				};

				using var connectTimeout = new CancellationTokenSource(
					TimeSpan.FromSeconds(3));

				await tcpClient.ConnectAsync(deviceIp, port, connectTimeout.Token);

				var factory = new ModbusFactory();
				var master = factory.CreateMaster(tcpClient);
				master.Transport.Retries = 0;

				// FC01：一次讀取三個連續 Coil
				bool[] lights = master.ReadCoils(unitId, firstCoil, coilCount);

				Console.WriteLine($"紅燈：{(lights[0] ? "亮" : "滅")}");
				Console.WriteLine($"黃燈：{(lights[1] ? "亮" : "滅")}");
				Console.WriteLine($"綠燈：{(lights[2] ? "亮" : "滅")}");

				if (!Console.IsInputRedirected) Console.ReadLine();
			}
			catch (OperationCanceledException)
			{
				Console.Error.WriteLine($"連線逾時：{deviceIp}:{port}");
				Environment.ExitCode = 1;
				if (!Console.IsInputRedirected) Console.ReadLine();
			}
			catch (Exception ex) when (ex is SocketException or IOException or TimeoutException)
			{
				Console.Error.WriteLine($"Modbus TCP 通訊失敗：{ex.Message}");
				Environment.ExitCode = 1;
				if (!Console.IsInputRedirected) Console.ReadLine();
			}
		}

		private sealed record LightResponse(bool SendSuccess, string? CurrentLight);

		private static readonly HttpClient LightApi = new()
		{
			BaseAddress = new Uri("http://localhost:5202/api/light/"),
			Timeout = TimeSpan.FromSeconds(5)
		};

		public Task SetLight(Enums.colorEnum lightColor, bool isOn)
			=> SetLight(lightColor.ToString(), isOn);

		/// <summary>透過 Web API 切換燈號，ESP32 會在下次輪詢時更新。</summary>
		/// <param name="lightColor">red、yellow 或 green，不區分大小寫。</param>
		/// <param name="isOn">true 切換至指定顏色，false 僅在該色亮起時關燈。</param>
		public async Task SetLight(string lightColor, bool isOn)
		{
			ArgumentException.ThrowIfNullOrWhiteSpace(lightColor);
			string color = lightColor.Trim().ToLowerInvariant();
			if (color is not ("red" or "yellow" or "green"))
				throw new ArgumentException("燈號必須是 red、yellow 或 green。", nameof(lightColor));

			if (!isOn)
			{
				var result = await LightApi.GetFromJsonAsync<LightResponse>("state");
				if (result is not { SendSuccess: true, CurrentLight: string current })
					throw new InvalidDataException("Invalid light state response.");
				if (!string.Equals(current.Trim(), color, StringComparison.OrdinalIgnoreCase))
					return;
			}

			using var response = await LightApi.PutAsync(isOn ? color : "off", null);
			response.EnsureSuccessStatusCode();
		}
	}
}
