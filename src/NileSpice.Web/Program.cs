using NileSpice.Application;
using NileSpice.Infrastructure;
using NileSpice.Infrastructure.Persistence;
using NileSpice.Web;
using NileSpice.Web.Logging;

var builder = WebApplication.CreateBuilder(args);

builder.AddSiteLogging();
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration, builder.Environment, externalFailurePath: "/account/sign-in?external=failed");
builder.Services.AddWeb(builder.Configuration, builder.Environment);

var app = builder.Build();

await using (var scope = app.Services.CreateAsyncScope())
{
    await scope.ServiceProvider.GetRequiredService<DatabaseInitializer>().RunAsync();
}

app.UseRequestLog();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/error");
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseStatusCodePagesWithReExecute("/error/{0}");
app.UseStaticFiles();
app.UsePhotos();
app.UseRequestLocalization();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();

public partial class Program;
