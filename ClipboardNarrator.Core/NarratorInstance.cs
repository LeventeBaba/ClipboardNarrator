using System.Security.Cryptography;
using System.Text;

namespace ClipboardNarrator;

public sealed class NarratorInstance : IDisposable
{
    private readonly Mutex mutex;

    private NarratorInstance(Mutex mutex) => this.mutex = mutex;

    public static NarratorInstance? TryAcquire()
    {
        var userKey = Convert.ToHexString(SHA256.HashData(
            Encoding.UTF8.GetBytes(NarratorSession.DataDirectory.ToUpperInvariant())));
        var mutex = new Mutex(false, $@"Local\ClipboardNarrator-{userKey}");
        try
        {
            if (mutex.WaitOne(0))
            {
                return new NarratorInstance(mutex);
            }
        }
        catch (AbandonedMutexException)
        {
            return new NarratorInstance(mutex);
        }
        catch
        {
            mutex.Dispose();
            throw;
        }

        mutex.Dispose();
        return null;
    }

    public void Dispose()
    {
        mutex.ReleaseMutex();
        mutex.Dispose();
    }
}
