namespace webAPICallWokwi;

/// <summary>
/// 共用燈號狀態 之 Function
/// </summary>
public sealed class LightState : IDisposable
{
	/// <summary>
	/// 用來控制同一時間只能有一個操作進入受保護的程式區段
	/// </summary>
	private readonly SemaphoreSlim gate = new(1, 1);

	/// <summary>
	/// 預設共用燈號狀態
	/// volatile 提供多執行緒之間的記憶體可見性保證
	/// 複合操作的同步仍然由 SemaphoreSlim 負責
	/// </summary>
	private volatile string activeLight = "off";

	/// <summary>
	/// 唯讀屬性-共用燈號狀態
	/// </summary>
	public string ActiveLight => activeLight;

	//上面public string ActiveLight => activeLight;等同於
	//public string ActiveLight
	//{
	//	get
	//	{
	//		return activeLight;
	//	}
	//}

	// Polls must wait for any pending device write to finish.

	/// <summary>
	/// 讀取目前燈號
	/// </summary>
	/// <returns></returns>
	public async Task<string> ReadAsync()
	{
		await gate.WaitAsync();
		try
		{
			return activeLight;
		}
		finally
		{
			gate.Release();
		}
	}

	/// <summary>
	/// 設定燈號
	/// </summary>
	/// <param name="state"></param>
	/// <param name="writeDevice"></param>
	/// <param name="cancellationToken"></param>
	/// <returns></returns>
	public async Task SetAsync(
		string state,
		Func<Task>? writeDevice = null,
		CancellationToken cancellationToken = default)
	{
		await gate.WaitAsync(cancellationToken);
		try
		{
			if (writeDevice is not null)
				await writeDevice();

			activeLight = state;
		}
		finally
		{
			gate.Release();
		}
	}

	/// <summary>
	/// 從裝置更新燈號
	/// 負責讀取外部裝置的燈號，並同步更新 ActiveLight
	/// </summary>
	/// <param name="readDevice"></param>
	/// <param name="cancellationToken"></param>
	/// <returns></returns>
	public async Task<string> RefreshAsync(Func<Task<string>> readDevice, CancellationToken cancellationToken)
	{
		await gate.WaitAsync(cancellationToken);
		try
		{
			string state = await readDevice();
			activeLight = state;
			return state;
		}
		finally
		{
			gate.Release();
		}
	}

	public void Dispose() => gate.Dispose();
}
