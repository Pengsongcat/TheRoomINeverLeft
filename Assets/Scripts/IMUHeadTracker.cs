using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Rotates this transform (e.g. the Main Camera) from a BNO08x quaternion streamed by an ESP32.
/// Source.UsbSerial: reads lines from the ESP-NOW receiver dongle on USB (lowest latency, macOS).
/// Source.Udp: says "hello" over Wi-Fi; the ESP32 streams back to whoever said hello.
/// Source.ZigSim: listens for the ZIG SIM phone app (JSON over UDP, Quaternion sensor on).
/// Messages:  {"r":..,"i":..,"j":..,"k":..}  rotation
///            {"recenter":1}                 button press -> current heading becomes forward
/// </summary>
public class IMUHeadTracker : MonoBehaviour
{
    public enum Source { UsbSerial, Udp, ZigSim }
    public Source source = Source.UsbSerial;

    [Header("USB Serial (receiver dongle)")]
    [Tooltip("e.g. /dev/cu.usbmodem1101. Leave empty to use the first USB serial port found.")]
    public string serialPort = "";

    [Header("UDP (Wi-Fi)")]
    [Tooltip("ESP32 IP address. Leave empty to broadcast to the whole network (no IP needed).")]
    public string espAddress = "";
    public int espPort = 4210;

    [Header("ZIG SIM (phone)")]
    [Tooltip("Port set in ZIG SIM's Settings (its default is 50000).")]
    public int zigSimPort = 50000;

    [Tooltip("Extra rotation to correct how the sensor is mounted. Tweak until looking straight ahead is level.")]
    public Vector3 mountOffsetEuler = Vector3.zero;

    [Tooltip("Reverse one rotation direction if it moves the wrong way (X = nod, Y = turn, Z = tilt to shoulder).")]
    public bool invertX, invertY, invertZ = true;

    [Tooltip("Recenter only the heading (yaw). Turn off to also reset pitch and roll.")]
    public bool recenterYawOnly = true;

    [Range(0f, 1f), Tooltip("0 = raw, higher = smoother but laggier")]
    public float smoothing = 0f;

    public bool logMessages = false;

    [Header("Debug")]
    public Key recenterKey = Key.R;
    [Tooltip("Logs packets/second and the longest gap between packets, once a second.")]
    public bool logStats = true;

    [Serializable] class Msg { public float r, i, j, k; public int recenter; }

    UdpClient udp;
    Thread receiveThread;
    volatile bool running;
    float nextHello;
    IPEndPoint helloTarget;

    Quaternion sensorRot = Quaternion.identity;   // latest, in Unity space
    Quaternion recenterRot = Quaternion.identity;
    volatile bool hasData, recenterPending = true; // recenter on first sample
    float lastRecenterTime = -1f;

    // Written by the receive thread, read in Update.
    readonly object gate = new object();
    Quaternion latestRaw = Quaternion.identity;
    volatile bool recenterReceived;

    // Stats (receive thread)
    readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
    int statCount; double statMaxGapMs, lastPacketMs, statStartMs;

    void Start()
    {
        running = true;
        if (source == Source.UsbSerial)
        {
            receiveThread = new Thread(SerialLoop) { IsBackground = true };
            receiveThread.Start();
            return;
        }

        if (source == Source.ZigSim)
        {
            udp = new UdpClient(zigSimPort);
            Debug.Log($"[IMU] Waiting for ZIG SIM on UDP port {zigSimPort}. In ZIG SIM set IP to {LocalIP()}, port {zigSimPort}, protocol UDP, format JSON, and turn on Quaternion.");
            receiveThread = new Thread(ReceiveLoop) { IsBackground = true };
            receiveThread.Start();
            return;
        }

        udp = new UdpClient(0) { EnableBroadcast = true };   // any free local port
        IPAddress ip = string.IsNullOrWhiteSpace(espAddress) ? IPAddress.Broadcast : Dns.GetHostAddresses(espAddress)[0];
        helloTarget = new IPEndPoint(ip, espPort);
        Debug.Log($"[IMU] Listening on UDP {((IPEndPoint)udp.Client.LocalEndPoint).Port}, saying hello to {helloTarget}");

        receiveThread = new Thread(ReceiveLoop) { IsBackground = true };
        receiveThread.Start();
    }

    static string LocalIP()
    {
        try
        {
            using var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            s.Connect("192.168.1.1", 9);   // no packet is sent; just picks the outgoing interface
            return ((IPEndPoint)s.LocalEndPoint).Address.ToString();
        }
        catch { return "<this Mac's IP>"; }
    }

    void ReceiveLoop()
    {
        var any = new IPEndPoint(IPAddress.Any, 0);
        while (running)
        {
            try
            {
                byte[] data = udp.Receive(ref any);   // blocks on this thread, never on Unity's
                if (logStats) Stat();
                Handle(Encoding.UTF8.GetString(data));
            }
            catch (SocketException) { }
            catch (ObjectDisposedException) { return; }
        }
    }

    // Reads newline-terminated messages from the dongle. Uses the tty device directly
    // (System.IO.Ports isn't available with this project's .NET Standard profile).
    System.IO.FileStream serial;
    static readonly string[] PortPatterns = { "cu.usbmodem*", "cu.usbserial*", "cu.SLAB_USBtoUART*", "cu.wchusbserial*" };

    static string[] FindPorts()
    {
        var list = new System.Collections.Generic.List<string>();
        foreach (var pat in PortPatterns) list.AddRange(System.IO.Directory.GetFiles("/dev", pat));
        return list.ToArray();
    }

    void SerialLoop()
    {
        while (running)
        {
            string port = serialPort;
            if (string.IsNullOrWhiteSpace(port))
            {
                var found = FindPorts();
                if (found.Length == 0) { Debug.LogWarning("[IMU] No USB serial port found - is the dongle plugged in?"); Thread.Sleep(2000); continue; }
                if (found.Length > 1) Debug.LogWarning($"[IMU] Several ports: {string.Join(", ", found)} - using {found[0]}. Set Serial Port to pick one.");
                port = found[0];
            }

            try
            {
                // Raw mode: no echo, no line editing, no CR/LF translation.
                var stty = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
                    "/bin/stty", $"-f {port} raw -echo 921600") { UseShellExecute = false, CreateNoWindow = true });
                stty?.WaitForExit(2000);

                serial = new System.IO.FileStream(port, System.IO.FileMode.Open, System.IO.FileAccess.ReadWrite,
                                                  System.IO.FileShare.ReadWrite, 1, false);
                Debug.Log($"[IMU] Reading {port}");
                var buf = new byte[512];
                var line = new StringBuilder();
                while (running)
                {
                    int n = serial.Read(buf, 0, buf.Length);   // blocks on this thread, never on Unity's
                    if (n <= 0) break;
                    for (int x = 0; x < n; x++)
                    {
                        char c = (char)buf[x];
                        if (c == '\n')
                        {
                            if (line.Length > 0 && line[0] == '{') { if (logStats) Stat(); Handle(line.ToString()); }
                            else if (line.Length > 0) Debug.Log($"[IMU] {line}");   // '#' info lines from the dongle
                            line.Clear();
                        }
                        else if (c != '\r' && line.Length < 256) line.Append(c);
                    }
                }
            }
            catch (Exception e) { if (running) Debug.LogWarning($"[IMU] Serial {port}: {e.Message}"); }
            finally { serial?.Dispose(); serial = null; }

            if (running) { Debug.Log("[IMU] Serial closed, retrying in 2s"); Thread.Sleep(2000); }
        }
    }

    void Stat()
    {
        double now = clock.Elapsed.TotalMilliseconds;
        if (lastPacketMs > 0) statMaxGapMs = Math.Max(statMaxGapMs, now - lastPacketMs);
        lastPacketMs = now;
        statCount++;
        if (now - statStartMs >= 1000)
        {
            Debug.Log($"[IMU] {statCount} packets/s, longest gap {statMaxGapMs:F0} ms");
            statCount = 0; statMaxGapMs = 0; statStartMs = now;
        }
    }

    // Runs on a background thread: only parse and store the newest sample.
    // ZIG SIM JSON: {"device":{...},"timestamp":"...","sensordata":{"quaternion":{"x":..,"y":..,"z":..,"w":..}, ...}}
    [Serializable] class ZigQuat { public float x, y, z, w; }
    [Serializable] class ZigData { public ZigQuat quaternion; }
    [Serializable] class ZigMsg { public ZigData sensordata; }
    bool zigWarned;

    void HandleZigSim(string json)
    {
        if (logMessages) Debug.Log($"[IMU] {json}");
        ZigMsg z;
        try { z = JsonUtility.FromJson<ZigMsg>(json); } catch { return; }
        if (z?.sensordata == null || !json.Contains("\"quaternion\""))
        {
            if (!zigWarned) { zigWarned = true; Debug.LogWarning($"[IMU] ZIG SIM message has no quaternion - turn on Quaternion in ZIG SIM's sensor list, and set format to JSON. Got: {json}"); }
            return;
        }
        var q = z.sensordata.quaternion;
        // Phone attitude is right-handed (iOS: X right, Y up the screen, Z out of the screen).
        // Unity is left-handed: flip Z and W, then tip 90 deg so a phone lying flat looks forward.
        lock (gate) latestRaw = Quaternion.Euler(90f, 0f, 0f) * new Quaternion(q.x, q.y, -q.z, -q.w);
        hasData = true;
    }

    void Handle(string json)
    {
        if (source == Source.ZigSim) { HandleZigSim(json); return; }
        if (logMessages) Debug.Log($"[IMU] {json}");
        Msg m;
        try { m = JsonUtility.FromJson<Msg>(json); } catch { return; }

        if (json.Contains("recenter"))
        {
            recenterReceived = true;   // the ESP32 sends it 3x; repeats are merged in Update
            return;
        }

        // BNO08x is right-handed (Z up); Unity is left-handed (Y up): swap Y/Z and flip handedness.
        lock (gate) latestRaw = new Quaternion(m.i, m.k, m.j, -m.r);
        hasData = true;
    }

    void Recenter()
    {
        if (recenterYawOnly)
        {
            Vector3 fwd = sensorRot * Vector3.forward;
            fwd.y = 0;
            recenterRot = fwd.sqrMagnitude > 1e-6f
                ? Quaternion.Inverse(Quaternion.LookRotation(fwd))
                : Quaternion.identity;
        }
        else
        {
            recenterRot = Quaternion.Inverse(sensorRot);
        }
    }

    void Update()
    {
        if (source == Source.Udp && udp != null && Time.time >= nextHello)
        {
            nextHello = Time.time + 0.25f;   // often: broadcasts get dropped on Wi-Fi
            try { udp.Send(new byte[] { (byte)'h', (byte)'e', (byte)'l', (byte)'l', (byte)'o' }, 5, helloTarget); }
            catch (Exception e) { Debug.LogWarning($"[IMU] hello failed: {e.Message}"); }
        }

        if (Keyboard.current != null && Keyboard.current[recenterKey].wasPressedThisFrame) recenterPending = true;
        if (recenterReceived)
        {
            recenterReceived = false;
            if (Time.time - lastRecenterTime > 0.3f) { recenterPending = true; Debug.Log("[IMU] Recenter"); }
            lastRecenterTime = Time.time;
        }
        if (!hasData) return;

        Quaternion raw;
        lock (gate) raw = latestRaw;
        // Flipping one component of the quaternion reverses rotation about that axis.
        if (invertX) raw.x = -raw.x;
        if (invertY) raw.y = -raw.y;
        if (invertZ) raw.z = -raw.z;
        sensorRot = raw * Quaternion.Euler(mountOffsetEuler);

        if (recenterPending) { Recenter(); recenterPending = false; }

        Quaternion target = recenterRot * sensorRot;
        transform.localRotation = smoothing > 0f
            ? Quaternion.Slerp(transform.localRotation, target, 1f - smoothing)
            : target;
    }

    void OnDestroy()
    {
        running = false;
        udp?.Close();
        serial?.Dispose();   // unblocks the read
    }
}
