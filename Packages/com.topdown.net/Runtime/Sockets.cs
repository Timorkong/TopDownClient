using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;

#if !UNITY_WEBGL || UNITY_EDITOR
using System.Net.WebSockets;
#endif

#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
using UnityEngine;
#endif

namespace TopDown.Net
{
    /// <summary>WebSocket 传输抽象：Editor/移动端用 ClientWebSocket，WebGL 用 jslib 桥接。</summary>
    public interface IGameSocket
    {
        bool IsOpen { get; }
        Task ConnectAsync(Uri uri, CancellationToken token);
        Task SendFrameAsync(byte[] payload, CancellationToken token);
        Task<byte[]> ReceiveFrameAsync(CancellationToken token);
        void Close();
    }

#if !UNITY_WEBGL || UNITY_EDITOR
    internal sealed class DotNetGameSocket : IGameSocket
    {
        private readonly ClientWebSocket socket = new ClientWebSocket();

        public bool IsOpen
        {
            get { return socket.State == WebSocketState.Open; }
        }

        public Task ConnectAsync(Uri uri, CancellationToken token)
        {
            return socket.ConnectAsync(uri, token);
        }

        public async Task SendFrameAsync(byte[] payload, CancellationToken token)
        {
            byte[] frame = FrameCodec.Encode(payload);
            await socket.SendAsync(new ArraySegment<byte>(frame), WebSocketMessageType.Binary, true, token);
        }

        public async Task<byte[]> ReceiveFrameAsync(CancellationToken token)
        {
            byte[] header = new byte[4];
            if (!await ReadExact(header, 4, token)) return null;

            int length = (header[0] << 24) | (header[1] << 16) | (header[2] << 8) | header[3];
            if (length <= 0 || length > 1024 * 1024) return null;

            byte[] payload = new byte[length];
            return await ReadExact(payload, length, token) ? payload : null;
        }

        private async Task<bool> ReadExact(byte[] buffer, int count, CancellationToken token)
        {
            int read = 0;
            while (read < count)
            {
                WebSocketReceiveResult result = await socket.ReceiveAsync(
                    new ArraySegment<byte>(buffer, read, count - read), token);
                if (result.MessageType == WebSocketMessageType.Close) return false;
                read += result.Count;
            }
            return true;
        }

        public void Close()
        {
            try
            {
                socket.Dispose();
            }
            catch
            {
            }
        }
    }
#endif

#if UNITY_WEBGL && !UNITY_EDITOR
    internal sealed class WebGLGameSocket : IGameSocket
    {
        private static readonly ConcurrentQueue<byte[]> queue = new ConcurrentQueue<byte[]>();
        private static TaskCompletionSource<byte[]> pending;
        private static TaskCompletionSource<bool> opening;
        private static WebGLGameSocket active;

        private bool connected;

        [DllImport("__Internal")]
        private static extern void TopDownWS_Create(string url, string goName);

        [DllImport("__Internal")]
        private static extern void TopDownWS_Send(string base64);

        [DllImport("__Internal")]
        private static extern void TopDownWS_Close();

        public bool IsOpen
        {
            get { return connected; }
        }

        public Task ConnectAsync(Uri uri, CancellationToken token)
        {
            active = this;
            opening = new TaskCompletionSource<bool>();
            GameObject receiver = new GameObject("WebGLSocketReceiver");
            UnityEngine.Object.DontDestroyOnLoad(receiver);
            receiver.AddComponent<WebGLSocketReceiver>();
            TopDownWS_Create(uri.ToString(), receiver.name);
            return WaitOpen(token);
        }

        private async Task WaitOpen(CancellationToken token)
        {
            Task completed = await Task.WhenAny(opening.Task, Task.Delay(-1, token));
            if (completed != opening.Task) throw new OperationCanceledException();
            await opening.Task;
        }

        public Task SendFrameAsync(byte[] payload, CancellationToken token)
        {
            TopDownWS_Send(Convert.ToBase64String(FrameCodec.Encode(payload)));
            return Task.CompletedTask;
        }

        public async Task<byte[]> ReceiveFrameAsync(CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                byte[] frame;
                if (queue.TryDequeue(out frame)) return FrameCodec.Decode(frame);

                TaskCompletionSource<byte[]> waiter = new TaskCompletionSource<byte[]>();
                pending = waiter;
                Task completed = await Task.WhenAny(waiter.Task, Task.Delay(-1, token));
                if (completed != waiter.Task) return null;

                frame = await waiter.Task;
                if (frame == null) return null;
                return FrameCodec.Decode(frame);
            }

            return null;
        }

        public void Close()
        {
            connected = false;
            TopDownWS_Close();
        }

        public static void HandleOpen()
        {
            if (active != null) active.connected = true;
            if (opening != null) opening.TrySetResult(true);
        }

        public static void HandleMessage(string base64)
        {
            byte[] frame = Convert.FromBase64String(base64);
            TaskCompletionSource<byte[]> waiter = pending;
            pending = null;
            if (waiter != null) waiter.TrySetResult(frame);
            else queue.Enqueue(frame);
        }

        public static void HandleError(string message)
        {
            if (opening != null) opening.TrySetException(new Exception(message));
            if (pending != null) pending.TrySetResult(null);
        }

        public static void HandleClose(string code)
        {
            if (active != null) active.connected = false;
            if (pending != null) pending.TrySetResult(null);
        }
    }

    /// <summary>接收浏览器 WebSocket 回调（只用于 WebGL）。</summary>
    public sealed class WebGLSocketReceiver : MonoBehaviour
    {
        public void OnWebGLOpen(string ignored) { WebGLGameSocket.HandleOpen(); }
        public void OnWebGLMessage(string base64) { WebGLGameSocket.HandleMessage(base64); }
        public void OnWebGLError(string message) { WebGLGameSocket.HandleError(message); }
        public void OnWebGLClose(string code) { WebGLGameSocket.HandleClose(code); }
    }
#endif
}
