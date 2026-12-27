// ScreenPinNotes - a desktop sticky notes app for Windows 11
// Copyright (C) 2026 umineko73
//
// This program is free software: you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation, version 3 of the License.
//
// This program is distributed in the hope that it will be useful,
// but WITHOUT ANY WARRANTY; without even the implied warranty of
// MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
// GNU General Public License for more details.
//
// You should have received a copy of the GNU General Public License
// along with this program.  If not, see <https://www.gnu.org/licenses/>.

using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace ScreenPinNotes.Services;

/// <summary>
/// 「このファイルを付箋で開いて」という頼みを、後から起動した側が、動いている本体へ渡す。
/// 同じユーザーどうしの名前付きパイプで、ファイルの場所だけを送る。
/// </summary>
public static class OpenRequest
{
    public const string Option = "--open";

    private const int MaxRequestBytes = 128 * 1024; // Windows の最長パス（32,767文字）が収まる
    private static readonly TimeSpan ReadTimeout = TimeSpan.FromSeconds(5);

    /// <summary>起動時の引数から開くファイルを読む。無ければ null。</summary>
    public static string? ParsePath(IReadOnlyList<string> args)
    {
        if (args.Count < 2 || args[0] != Option || string.IsNullOrWhiteSpace(args[1])) return null;
        try { return Path.GetFullPath(args[1]); }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException) { return null; }
    }

    /// <summary>本体ごとのパイプの名前。フォルダの場所は長いことがあるので短い印にする。</summary>
    public static string PipeName(string instanceKey)
        => "ScreenPinNotes.Open." + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(instanceKey)))[..32];

    /// <summary>本体へ渡す。本体がまだ起動の途中なら、受け取れるようになるまで少し待つ。</summary>
    public static bool TrySend(string pipeName, string path, int timeoutMs = 10_000)
    {
        try
        {
            using var pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.Out, PipeOptions.CurrentUserOnly);
            pipe.Connect(timeoutMs);
            // 前に出る権利は、右クリックで起動されたこちらが持っている。本体へ譲る。
            AllowSetForegroundWindow(-1);
            pipe.Write(Encoding.UTF8.GetBytes(path));
            pipe.Flush();
            return true;
        }
        catch (Exception ex) when (ex is IOException or TimeoutException or UnauthorizedAccessException) { return false; }
    }

    /// <summary>頼みを待ち続ける。<paramref name="received"/> は別スレッドで呼ばれる。</summary>
    public static async Task ListenAsync(string pipeName, Action<string> received, CancellationToken cancellation)
    {
        while (!cancellation.IsCancellationRequested)
        {
            try
            {
                using var pipe = new NamedPipeServerStream(pipeName, PipeDirection.In, 1,
                    PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                await pipe.WaitForConnectionAsync(cancellation).ConfigureAwait(false);
                using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
                limit.CancelAfter(ReadTimeout); // つないだまま黙る相手に、次の頼みを止めさせない
                if (await ReadAsync(pipe, limit.Token).ConfigureAwait(false) is { Length: > 0 } path)
                    received(path);
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                ErrorReporter.ReportNonFatal("Open request", ex);
                try { await Task.Delay(1000, cancellation).ConfigureAwait(false); }
                catch (OperationCanceledException) { }
            }
        }
    }

    private static async Task<string?> ReadAsync(Stream pipe, CancellationToken cancellation)
    {
        using var data = new MemoryStream();
        var buffer = new byte[4096];
        int read;
        while ((read = await pipe.ReadAsync(buffer, cancellation).ConfigureAwait(false)) > 0)
        {
            if (data.Length + read > MaxRequestBytes) return null;
            data.Write(buffer, 0, read);
        }
        return Encoding.UTF8.GetString(data.ToArray());
    }

    [DllImport("user32.dll")]
    private static extern bool AllowSetForegroundWindow(int processId);
}
