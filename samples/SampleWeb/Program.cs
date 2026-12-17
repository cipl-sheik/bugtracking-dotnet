using CiplNew.BugTracking;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddBugTracking(builder.Configuration);

var app = builder.Build();
app.UseBugTracking();

app.MapGet("/", () => "AppRadar .NET sample");
app.MapGet("/boom", () =>
{
    throw new InvalidOperationException("Sample exception for AppRadar");
});

app.Run();
