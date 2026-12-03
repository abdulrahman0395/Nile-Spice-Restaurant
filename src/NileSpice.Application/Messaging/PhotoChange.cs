using NileSpice.Application.Abstractions;
using NileSpice.Domain.Common;

namespace NileSpice.Application.Messaging;

/// <summary>Keeps the photo files in step with the database: no file is left behind, and none goes missing.</summary>
internal sealed class PhotoChange(IPhotoStore photos)
{
    /// <summary>
    /// Runs <paramref name="save"/> with the link to store: the uploaded photo when there is one, otherwise <paramref name="link"/>.
    /// If it worked, the old photo goes. If not, the uploaded one does.
    /// </summary>
    public async Task<TResult> ApplyAsync<TResult>(
        PhotoUpload? upload, string? link, string? oldLink, Func<string?, Task<TResult>> save, CancellationToken cancellationToken)
        where TResult : Result, IFailable<TResult>
    {
        if (upload is not null)
        {
            var stored = await photos.SaveAsync(upload, cancellationToken);
            if (stored.IsFailure) return TResult.FromErrors(stored.Errors);
            link = stored.Value;
        }

        var worked = false;
        try
        {
            var result = await save(link);
            worked = result.IsSuccess;
            return result;
        }
        finally
        {
            // Not cancelled with the request: by now the database has already changed, or never will.
            if (!worked && upload is not null) await photos.DeleteIfUnusedAsync(link, CancellationToken.None);
            if (worked && oldLink != link) await photos.DeleteIfUnusedAsync(oldLink, CancellationToken.None);
        }
    }

    public Task ForgetAsync(string? link) => photos.DeleteIfUnusedAsync(link, CancellationToken.None);
}
