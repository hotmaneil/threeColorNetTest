

using ModbusTcpDemo;
using static ModbusTcpDemo.Enums;

Common common = new Common();

await common.SetLight(colorEnum.Green, true);

await common.ReadLights();