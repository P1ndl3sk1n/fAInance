using System.Text.Json.Serialization;
using fAInance.Services;
using fAInance.Web.Components;
using fAInance.Web.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

// Business layer (MongoDB options, context and services).
builder.Services.AddFinanceServices(builder.Configuration);

// Web layer.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.AddProblemDetails();
// Handlers run in registration order; the first one that handles the exception wins.
builder.Services.AddExceptionHandler<DatabaseUnavailableExceptionHandler>();
builder.Services.AddExceptionHandler<ServiceExceptionHandler>();

var app = builder.Build();

app.UseExceptionHandler();
if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseHttpsRedirection();

app.UseStaticFiles();
app.UseAntiforgery();

app.MapControllers();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
