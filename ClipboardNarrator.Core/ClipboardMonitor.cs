using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Threading.Channels;

namespace ClipboardNarrator;

internal sealed partial class ClipboardMonitor : IDisposable
{
    private const uint ClipboardUpdate = 0x031D;
    private const uint Quit = 0x0012;
    private const uint UnicodeText = 13;
    private readonly CancellationTokenSource cancellation = new();
    private readonly TaskCompletionSource<uint> initialized = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly Channel<bool> changes = Channel.CreateBounded<bool>(new BoundedChannelOptions(1)
    {
        SingleReader = true,
        FullMode = BoundedChannelFullMode.DropWrite
    });
    private readonly Thread listener;
    private readonly Task reader;
    private readonly uint listenerId;

    public ClipboardMonitor(Func<SpeechConfiguration> settings, Action<ClipboardMonitor, string> onText,
        Action<string> onError)
    {
        listener = new Thread(Listen) { IsBackground = true, Name = "ClipboardNarrator clipboard listener" };
        listener.Start();
        try
        {
            listenerId = initialized.Task.GetAwaiter().GetResult();
        }
        catch
        {
            listener.Join();
            cancellation.Dispose();
            throw;
        }

        reader = Task.Run(async () =>
        {
            var token = cancellation.Token;
            try
            {
                await foreach (var _ in changes.Reader.ReadAllAsync(token).ConfigureAwait(false))
                {
                    var current = settings();
                    await Task.Delay(current.ClipboardReadDelayMilliseconds, token).ConfigureAwait(false);
                    var text = await ReadTextAsync(current, token).ConfigureAwait(false);
                    if (text is not null && !token.IsCancellationRequested)
                    {
                        onText(this, text);
                    }
                }
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
            }
            catch (Exception ex)
            {
                if (!token.IsCancellationRequested)
                {
                    onError(ex.Message);
                }
            }
        });
    }

    public void ReadCurrentText() => changes.Writer.TryWrite(true);

    public void Dispose()
    {
        cancellation.Cancel();
        PostThreadMessage(listenerId, Quit, 0, 0);
        listener.Join();
        // Delayed clipboard rendering can wait for a message from the caller's UI thread.
        _ = reader.ContinueWith(static (_, state) => ((CancellationTokenSource)state!).Dispose(),
            cancellation, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
    }

    private void Listen()
    {
        nint window = 0;
        try
        {
            // STATIC is a system class. The message-only window has no visible controls.
            window = CreateWindowEx(0, "STATIC", null, 0, 0, 0, 0, 0, -3, 0, 0, 0);
            if (window == 0 || AddClipboardFormatListener(window) == 0)
            {
                throw new Win32Exception(Marshal.GetLastPInvokeError());
            }

            initialized.SetResult(GetCurrentThreadId());
            int result;
            while ((result = GetMessage(out var message, 0, 0, 0)) > 0)
            {
                if (message.Id == ClipboardUpdate && message.Window == window)
                {
                    ReadCurrentText();
                }
                else
                {
                    DispatchMessage(in message);
                }
            }

            if (result < 0)
            {
                changes.Writer.TryComplete(new Win32Exception(Marshal.GetLastPInvokeError()));
            }
        }
        catch (Exception ex)
        {
            initialized.TrySetException(ex);
            changes.Writer.TryComplete(ex);
        }
        finally
        {
            if (window != 0)
            {
                RemoveClipboardFormatListener(window);
                DestroyWindow(window);
            }

            changes.Writer.TryComplete();
        }
    }

    private static async Task<string?> ReadTextAsync(SpeechConfiguration settings, CancellationToken token)
    {
        for (int attempt = 1; attempt <= settings.ClipboardReadRetryCount; attempt++)
        {
            token.ThrowIfCancellationRequested();
            if (TryReadUnicodeText(out var text))
            {
                return text;
            }

            if (attempt < settings.ClipboardReadRetryCount)
            {
                await Task.Delay(settings.ClipboardReadRetryDelayMilliseconds, token).ConfigureAwait(false);
            }
        }

        return null;
    }

    private static unsafe bool TryReadUnicodeText(out string? text)
    {
        text = null;
        if (OpenClipboard(0) == 0)
        {
            return false;
        }

        try
        {
            var handle = GetClipboardData(UnicodeText);
            if (handle == 0)
            {
                return true;
            }

            var pointer = GlobalLock(handle);
            if (pointer == 0)
            {
                return false;
            }

            try
            {
                nuint length = GlobalSize(handle) / sizeof(char);
                if (length <= int.MaxValue)
                {
                    var buffer = new ReadOnlySpan<char>((void*)pointer, (int)length);
                    int terminator = buffer.IndexOf('\0');
                    if (terminator >= 0)
                    {
                        text = new string(buffer[..terminator]);
                    }
                }

                return true;
            }
            finally
            {
                GlobalUnlock(handle);
            }
        }
        finally
        {
            CloseClipboard();
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeMessage
    {
        public nint Window;
        public uint Id;
        public nuint WParam;
        public nint LParam;
        public uint Time;
        public int X;
        public int Y;
        public uint Private;
    }

    [LibraryImport("user32.dll", EntryPoint = "CreateWindowExW", SetLastError = true,
        StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint CreateWindowEx(uint extendedStyle, string className, string? windowName, uint style,
        int x, int y, int width, int height, nint parent, nint menu, nint instance, nint parameter);

    [LibraryImport("user32.dll", SetLastError = true)]
    private static partial int AddClipboardFormatListener(nint window);

    [LibraryImport("user32.dll")]
    private static partial int RemoveClipboardFormatListener(nint window);

    [LibraryImport("user32.dll")]
    private static partial int DestroyWindow(nint window);

    [LibraryImport("user32.dll", EntryPoint = "GetMessageW", SetLastError = true)]
    private static partial int GetMessage(out NativeMessage message, nint window, uint minimum, uint maximum);

    [LibraryImport("user32.dll", EntryPoint = "DispatchMessageW")]
    private static partial nint DispatchMessage(in NativeMessage message);

    [LibraryImport("user32.dll", EntryPoint = "PostThreadMessageW")]
    private static partial int PostThreadMessage(uint threadId, uint message, nuint wParam, nint lParam);

    [LibraryImport("kernel32.dll")]
    private static partial uint GetCurrentThreadId();

    [LibraryImport("user32.dll")]
    private static partial int OpenClipboard(nint owner);

    [LibraryImport("user32.dll")]
    private static partial int CloseClipboard();

    [LibraryImport("user32.dll")]
    private static partial nint GetClipboardData(uint format);

    [LibraryImport("kernel32.dll")]
    private static partial nint GlobalLock(nint handle);

    [LibraryImport("kernel32.dll")]
    private static partial int GlobalUnlock(nint handle);

    [LibraryImport("kernel32.dll")]
    private static partial nuint GlobalSize(nint handle);
}
