using System.Net;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddSingleton<webAPICallWokwi.LightState>();
builder.Services.AddControllers();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
	app.MapOpenApi();
}

// Wokwi's local gateway polls this read-only endpoint over HTTP during development.
app.UseWhen(
	context => !(app.Environment.IsDevelopment()
		&& HttpMethods.IsGet(context.Request.Method)
		&& context.Request.Path.Equals("/api/light/state", StringComparison.OrdinalIgnoreCase)
		&& context.Connection.RemoteIpAddress is { } remoteAddress
		&& IPAddress.IsLoopback(remoteAddress)),
	branch => branch.UseHttpsRedirection());

app.UseAuthorization();

app.MapControllers();

app.Run();
