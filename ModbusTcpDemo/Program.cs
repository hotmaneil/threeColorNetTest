using System.IO;
using System.Net.Sockets;
using NModbus;

const string deviceIp = "192.168.1.100";
const int port = 502;
const byte unitId = 1;
const ushort firstCoil = 0;
const ushort coilCount = 3;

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

	Console.ReadLine();
}
catch (OperationCanceledException)
{
	Console.Error.WriteLine($"連線逾時：{deviceIp}:{port}");
	Environment.ExitCode = 1;
	Console.ReadLine();
}
catch (Exception ex) when (ex is SocketException or IOException or TimeoutException)
{
	Console.Error.WriteLine($"Modbus TCP 通訊失敗：{ex.Message}");
	Environment.ExitCode = 1;
	Console.ReadLine();
}