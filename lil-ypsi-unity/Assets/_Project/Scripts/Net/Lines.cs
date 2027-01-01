using System;
using System.Collections.Generic;

namespace LilYpsi.Net
{
    /// <summary>A connection that carries short texts. The browser has one, the editor another, and the tests a pretend one.</summary>
    public interface ILine
    {
        bool Open { get; }
        /// <summary>It was closed or never came about. A closed line does not open again.</summary>
        bool Closed { get; }
        void Send(string text);
        /// <summary>Adds everything that came in since the last time.</summary>
        void Receive(List<string> to);
        void Close();
    }

#if UNITY_WEBGL && !UNITY_EDITOR
    /// <summary>The browser's own WebSocket, through Plugins/WebGL/Relay.jslib.</summary>
    public class WebLine : ILine
    {
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern string LilYpsiRelayAddress();
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern void LilYpsiRelayOpen(string address);
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern int LilYpsiRelayState();
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern void LilYpsiRelaySend(string text);
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern int LilYpsiRelayWaiting();
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern string LilYpsiRelayTake();
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern void LilYpsiRelayClose();

        public static string Address => LilYpsiRelayAddress();
        public WebLine(string address) => LilYpsiRelayOpen(address);
        public bool Open => LilYpsiRelayState() == 2;
        public bool Closed => LilYpsiRelayState() == 3;
        public void Send(string text) => LilYpsiRelaySend(text);
        public void Close() => LilYpsiRelayClose();
        public void Receive(List<string> to) { if (LilYpsiRelayWaiting() > 0) to.AddRange(LilYpsiRelayTake().Split('\n')); }
    }
#else
    /// <summary>The same with .NET, for the editor and a desktop version.</summary>
    public class SocketLine : ILine
    {
        readonly System.Net.WebSockets.ClientWebSocket socket = new();
        readonly System.Collections.Concurrent.ConcurrentQueue<string> came = new();
        readonly System.Threading.CancellationTokenSource stop = new();
        readonly System.Threading.SemaphoreSlim sending = new(1, 1);
        volatile bool closed;

        public SocketLine(string address) => _ = Run(address);
        public bool Open => !closed && socket.State == System.Net.WebSockets.WebSocketState.Open;
        public bool Closed => closed;

        async System.Threading.Tasks.Task Run(string address)
        {
            try
            {
                await socket.ConnectAsync(new Uri(address), stop.Token).ConfigureAwait(false);
                var bytes = new byte[16384];
                var whole = new System.IO.MemoryStream();
                while (true)
                {
                    var part = await socket.ReceiveAsync(new ArraySegment<byte>(bytes), stop.Token).ConfigureAwait(false);
                    if (part.MessageType == System.Net.WebSockets.WebSocketMessageType.Close) break;
                    whole.Write(bytes, 0, part.Count);
                    if (!part.EndOfMessage) continue;
                    came.Enqueue(System.Text.Encoding.UTF8.GetString(whole.ToArray()));
                    whole.SetLength(0);
                }
            }
            catch (Exception) { /* no relay there: the game goes on alone */ }
            closed = true;
        }

        public async void Send(string text)
        {
            try
            {
                await sending.WaitAsync(stop.Token).ConfigureAwait(false);
                try { await socket.SendAsync(new ArraySegment<byte>(System.Text.Encoding.UTF8.GetBytes(text)), System.Net.WebSockets.WebSocketMessageType.Text, true, stop.Token).ConfigureAwait(false); }
                finally { sending.Release(); }
            }
            catch (Exception) { closed = true; }
        }

        public void Receive(List<string> to) { while (came.TryDequeue(out string text)) to.Add(text); }
        public void Close() { closed = true; stop.Cancel(); socket.Abort(); }
    }
#endif
}
