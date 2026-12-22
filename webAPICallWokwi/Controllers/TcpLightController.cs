using Microsoft.AspNetCore.Mvc;
using NModbus;
using webAPICallWokwi.Models;
using System.Net.Sockets;

namespace webAPICallWokwi.Controllers;

[Route("api/tcpLight")]
[ApiController]
public class TcpLightController(IConfiguration configuration, LightState lights) : ControllerBase
{
	[HttpPut]
	[LightInputValidation]
	public async Task<ActionResult<responseModel>> SetLight([FromBody] InputModel model, CancellationToken cancellationToken)
	{
		try
		{
			string? state = model.light?.Trim().ToLowerInvariant();
			if (state is null || !Enum.IsDefined(typeof(Enums.colorEnum), state))
				return BadRequest(Failure("light 必須是 red、yellow、green 或 off。"));

			Task WriteRequestedLightAsync()
			{
				return WriteDeviceAsync(state);
			}

			await lights.SetAsync(state, WriteRequestedLightAsync, cancellationToken);
			return Ok(new responseModel
			{
				sendSuccess = true,
				currentLight = state,
				message = "燈號設定成功"
			});
		}
		catch (Exception ex) when (ex is OperationCanceledException or TimeoutException)
		{
			return StatusCode(504, Failure("Modbus TCP 連線逾時"));
		}
		catch (Exception ex) when (ex is SocketException or IOException or SlaveException)
		{
			return StatusCode(502, Failure("Modbus TCP 寫入失敗，請確認 Wokwi 已啟動並支援 FC15"));
		}
	}

	[HttpGet("state")]
	[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
	public async Task<ActionResult<responseModel>> GetState(CancellationToken cancellationToken)
	{
		try
		{
			string state = await lights.RefreshAsync(ReadDeviceAsync, cancellationToken);
			return Ok(new responseModel
			{
				sendSuccess = true,
				currentLight = state,
				message = "燈號讀取成功"
			});
		}
		catch (Exception ex) when (ex is OperationCanceledException or TimeoutException)
		{
			return StatusCode(504, Failure("Modbus TCP 讀取逾時", "燈號讀取失敗"));
		}
		catch (InvalidDataException)
		{
			return StatusCode(502, Failure("Wokwi 回傳的燈號組合無效。", "燈號讀取失敗"));
		}
		catch (Exception ex) when (ex is SocketException or IOException or SlaveException)
		{
			return StatusCode(502, Failure("Modbus TCP 讀取失敗，請確認 Wokwi 已啟動並支援 FC01。", "燈號讀取失敗"));
		}
	}

	/// <summary>
	/// 讀取燈號
	/// </summary>
	/// <returns></returns>
	/// <exception cref="InvalidDataException"></exception>
	private Task<string> ReadDeviceAsync()
	{
		return WithDeviceAsync(ReadOperationAsync);
	}

	/// <summary>
	/// 讀取燈號對應
	/// </summary>
	/// <param name="master"></param>
	/// <returns></returns>
	/// <exception cref="InvalidDataException"></exception>
	private static async Task<string> ReadOperationAsync(IModbusMaster master)
	{
		bool[] coils = await master.ReadCoilsAsync(1, 0, 3);
		return coils switch
		{
			[true, false, false] => "red",
			[false, true, false] => "yellow",
			[false, false, true] => "green",
			[false, false, false] => "off",
			_ => throw new InvalidDataException()
		};
	}

	/// <summary>
	/// 寫入燈號
	/// </summary>
	/// <param name="state"></param>
	/// <returns></returns>
	private Task WriteDeviceAsync(string state)
	{
		return WithDeviceAsync(WriteOperationAsync, state);
	}

	/// <summary>
	/// 透過 FC15 一次寫入紅、黃、綠三個 Coil。
	/// </summary>
	/// <param name="master"></param>
	/// <param name="state"></param>
	/// <returns></returns>
	private static async Task<string> WriteOperationAsync(IModbusMaster master, string state)
	{
		bool[] coils =
		[
			state == "red",
			state == "yellow",
			state == "green"
		];

		await master.WriteMultipleCoilsAsync(1, 0, coils);
		return state;
	}

	/// <summary>
	/// 將此次寫入的燈號傳給操作方法，沿用讀取時的連線管理。
	/// </summary>
	/// <param name="operation"></param>
	/// <param name="state"></param>
	/// <returns></returns>
	private Task<string> WithDeviceAsync(
		Func<IModbusMaster, string, Task<string>> operation,
		string state)
	{
		var command = new LightWriteCommand(operation, state);
		return WithDeviceAsync(command.ExecuteAsync);
	}

	/// <summary>
	/// 保存單次寫入的操作與燈號，供連線完成後執行。
	/// </summary>
	/// <param name="operation"></param>
	/// <param name="state"></param>
	private sealed class LightWriteCommand(
		Func<IModbusMaster, string, Task<string>> operation,
		string state)
	{
		public Task<string> ExecuteAsync(IModbusMaster master)
		{
			return operation(master, state);
		}
	}

	/// <summary>
	/// 統一管理 Modbus TCP 的連線、執行操作及釋放資源，讓讀取和寫入燈號共用相同的連線處理邏輯
	/// </summary>
	/// <param name="operation">要執行的 Modbus 操作</param>
	/// <returns></returns>
	private async Task<string> WithDeviceAsync(Func<IModbusMaster, Task<string>> operation)
	{
		using var client = new TcpClient
		{
			ReceiveTimeout = 2000,
			SendTimeout = 2000
		};

		using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(3));

		await client.ConnectAsync(
			"127.0.0.1",
			configuration.GetValue("Modbus:Port", 1502),
			timeout.Token);

		using var master = new ModbusFactory().CreateMaster(client);

		// 表示通訊失敗時不自動重試，直接將例外交給上層處理
		master.Transport.Retries = 0;

		return await operation(master);
	}

	private responseModel Failure(string error, string message = "燈號設定失敗") => new()
	{
		sendSuccess = false,
		currentLight = lights.ActiveLight,
		message = message,
		errorMessage = error
	};
}
