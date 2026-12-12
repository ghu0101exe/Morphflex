using Morphflex.Core;

namespace Morphflex.Platform;

internal sealed class QuotaRefreshGate(RuntimePaths paths)
{
    public FileStream? TryAccount(Guid accountId)
    {
        paths.DirectoryAt("quota-locks");
        return TryLock(paths.At("quota-locks", $"{accountId:N}.lock"), FileMode.OpenOrCreate);
    }

    public async Task<FileStream?> WaitForSlotAsync(CancellationToken cancellation)
    {
        using var queue = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        queue.CancelAfter(TimeSpan.FromSeconds(30));
        try
        {
            while (true)
            {
                queue.Token.ThrowIfCancellationRequested();
                for (int slot = 0; slot < 2; slot++)
                    if (TryLock(paths.At("quota-locks", $"slot-{slot}.lock"), FileMode.OpenOrCreate) is { } lease)
                        return lease;
                await Task.Delay(100, queue.Token).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (!cancellation.IsCancellationRequested) { return null; }
    }

    public bool IsPending(Guid accountId)
    {
        var file = paths.At("quota-locks", $"{accountId:N}.lock");
        if (!File.Exists(file)) return false;
        try
        {
            using var lease = TryLock(file, FileMode.Open);
            return lease is null;
        }
        catch (FileNotFoundException) { return false; }
    }

    private static FileStream? TryLock(string file, FileMode mode)
    {
        try { return new(file, mode, FileAccess.ReadWrite, FileShare.None); }
        catch (IOException e) when ((e.HResult & 0xffff) is 32 or 33) { return null; }
    }
}
