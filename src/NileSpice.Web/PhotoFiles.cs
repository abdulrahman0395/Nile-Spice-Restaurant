using Microsoft.Extensions.FileProviders;
using NileSpice.Infrastructure.Photos;

namespace NileSpice.Web;

public static class PhotoFiles
{
    /// <summary>Shows the uploaded photos. A photo never changes after it is saved, so browsers may keep it.</summary>
    public static void UsePhotos(this WebApplication app) => app.UseStaticFiles(new StaticFileOptions
    {
        FileProvider = new PhysicalFileProvider(app.Services.GetRequiredService<PhotoFolder>().Path),
        RequestPath = PhotoFolder.Address,
        OnPrepareResponse = context =>
        {
            context.Context.Response.Headers.CacheControl = "public, max-age=31536000, immutable";
            context.Context.Response.Headers.XContentTypeOptions = "nosniff";
        }
    });
}
