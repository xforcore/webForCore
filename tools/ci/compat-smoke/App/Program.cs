using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using WebFormsForCore.Hosting.IIS;

public class Program
{
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        builder.Services.AddWebForms();
        var app = builder.Build();
        app.UseWebForms(o => o.HandleAllRequestsWithWebForms());
        app.Run();
    }
}
