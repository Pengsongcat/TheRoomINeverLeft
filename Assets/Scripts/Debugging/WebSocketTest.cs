using System;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>
/// Minimal WebSocket client for testing an ESP32 IMU stream.
/// Connects to the address, logs "Connected", and logs each message received.
/// </summary>
public class WebSocketTest : MonoBehaviour
{
    [Tooltip("e.g. ws://192.168.1.50:81/")]
    public string address = "ws://192.168.1.50:81/";
    public bool logMessages = true;

    ClientWebSocket socket;
    CancellationTokenSource cts;

    async void Start()
    {
        cts = new CancellationTokenSource();
        socket = new ClientWebSocket();
        try
        {
            Debug.Log($"[WebSocketTest] Connecting to {address}...");
            await socket.ConnectAsync(new Uri(address), cts.Token);
            Debug.Log("[WebSocketTest] Connected");
            await ReceiveLoop();
        }
        catch (OperationCanceledException) { }
        catch (Exception e)
        {
            Debug.LogError($"[WebSocketTest] Connection failed: {e.Message}");
        }
    }

    async Task ReceiveLoop()
    {
        var buffer = new byte[4096];
        var sb = new StringBuilder();
        while (socket.State == WebSocketState.Open && !cts.IsCancellationRequested)
        {
            var result = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), cts.Token);
            if (result.MessageType == WebSocketMessageType.Close)
            {
                Debug.Log("[WebSocketTest] Server closed the connection");
                break;
            }
            sb.Append(Encoding.UTF8.GetString(buffer, 0, result.Count));
            if (result.EndOfMessage)
            {
                if (logMessages) Debug.Log($"[WebSocketTest] {sb}");
                sb.Clear();
            }
        }
    }

    void OnDestroy()
    {
        cts?.Cancel();
        socket?.Dispose();
    }
}
