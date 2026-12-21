using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using KeyView.Core.Models;

namespace KeyView.Core.Scanning;

/// <summary>
/// Lists locally hosted services from the OS listening-socket table (no traffic is sent).
/// Classifies well-known ports (dev servers, databases, AI runtimes, remote access) and flags whether
/// a listener is loopback-only (localhost) or exposed to the network.
/// </summary>
public sealed class LocalServiceScanner
{
    private readonly Func<IEnumerable<IPEndPoint>> _listeners;
    private readonly bool _networkAvailable;

    public LocalServiceScanner() : this(GetActiveTcpListeners, GetNetworkAvailable()) { }

    public LocalServiceScanner(Func<IEnumerable<IPEndPoint>> listenersProvider, bool? networkAvailable = null)
    {
        _listeners = listenersProvider;
        _networkAvailable = networkAvailable ?? GetNetworkAvailable();
    }

    public static IEnumerable<IPEndPoint> GetActiveTcpListeners()
    {
        try { return IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners(); }
        catch { return Array.Empty<IPEndPoint>(); }
    }

    public static bool GetNetworkAvailable()
    {
        try
        {
            if (!NetworkInterface.GetIsNetworkAvailable()) return false;
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up) continue;
                if (ni.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) continue;
                var props = ni.GetIPProperties();
                if (props.GatewayAddresses.Count > 0) return true;
                foreach (var ua in props.UnicastAddresses)
                    if (ua.Address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(ua.Address)) return true;
            }
        }
        catch { /* ignore */ }
        return false;
    }

    public bool HasNetworkAccess => _networkAvailable;

    public IReadOnlyList<LocalServiceFinding> Scan()
    {
        var byPort = new Dictionary<int, (HashSet<string> Addrs, bool Loopback, bool Any)>();

        foreach (var ep in _listeners())
        {
            if (ep.Port <= 0) continue;
            // Udp listeners are not returned by GetActiveTcpListeners; guard anyway
            bool loopback = IPAddress.IsLoopback(ep.Address);
            bool any = ep.Address.Equals(IPAddress.Any) || ep.Address.Equals(IPAddress.IPv6Any);
            if (!byPort.TryGetValue(ep.Port, out var entry))
                entry = (new HashSet<string>(StringComparer.OrdinalIgnoreCase), false, false);
            var addr = addrText(ep.Address);
            entry.Addrs.Add(addr);
            entry.Loopback |= loopback;
            entry.Any |= any;
            byPort[ep.Port] = entry;
        }

        var list = new List<LocalServiceFinding>();
        foreach (var kv in byPort)
        {
            int port = kv.Key;
            var (addrs, loopback, any) = kv.Value;
            bool exposed = any || addrs.Any(a => a != "127.0.0.1" && a != "::1");
            bool loopbackOnly = loopback && !exposed;
            var (service, description, http) = Describe(port);
            var ordered = addrs.OrderBy(a => a == "127.0.0.1" || a == "::1" ? 0 : a == "0.0.0.0" || a == "::" ? 1 : 2).ToList();
            string url = http ? $"http://localhost:{port}/" : $"tcp://127.0.0.1:{port}";
            list.Add(new LocalServiceFinding(
                Id: $"svc:{port}",
                Port: port,
                Bind: loopbackOnly ? "Loopback" : "All interfaces",
                Addresses: string.Join(", ", ordered),
                Service: service,
                Description: description,
                IsLoopbackOnly: loopbackOnly,
                IsExposedToNetwork: exposed,
                HttpLikely: http,
                Url: url));
        }

        return list
            .OrderByDescending(s => s.IsLoopbackOnly && s.HttpLikely)
            .ThenByDescending(s => IsDevLike(s.Port))
            .ThenBy(s => s.Port)
            .ToList();
    }

    private static string addrText(IPAddress a)
    {
        if (a.Equals(IPAddress.Any) || a.Equals(IPAddress.IPv6Any)) return a.AddressFamily == AddressFamily.InterNetwork ? "0.0.0.0" : "::";
        if (IPAddress.IsLoopback(a)) return a.AddressFamily == AddressFamily.InterNetwork ? "127.0.0.1" : "::1";
        if (a.IsIPv4MappedToIPv6) return a.MapToIPv4().ToString();
        return a.ToString();
    }

    public static bool IsDevLike(int port) => DevPorts.Contains(port);

    private static readonly HashSet<int> DevPorts = new()
    {
        3000, 3001, 4200, 4321, 5000, 5001, 5173, 5174, 5500, 8000, 8001, 8080, 8081, 8443, 8888,
        11434, 1234, 1420, 19000, 19006, 24678, 5432, 3306, 6379, 27017, 5984, 9200, 2181, 15672, 5672,
    };

    private static readonly Dictionary<int, (string Service, string Description, bool Http)> KnownPorts = new()
    {
        [11434] = ("Ollama", "Ollama local AI runtime API (localhost)", true),
        [3000] = ("Dev server", "Node.js / Next.js / React / GraphQL dev server (port 3000)", true),
        [3001] = ("Dev server", "Secondary Node.js / Next.js dev server (port 3001)", true),
        [4200] = ("Angular dev server", "Angular CLI dev server (port 4200)", true),
        [4321] = ("Astro dev server", "Astro dev server (port 4321)", true),
        [5173] = ("Vite dev server", "Vite dev server (port 5173)", true),
        [5174] = ("Vite dev server", "Vite dev server secondary instance (port 5174)", true),
        [1234] = ("Dev server", "Common API / dev server port (1234)", true),
        [1420] = ("Tauri dev", "Tauri desktop dev server (port 1420)", true),
        [5000] = ("Dev server", "Flask / ASP.NET / dev server (port 5000)", true),
        [5001] = ("Dev server (HTTPS)", "ASP.NET / dev server HTTPS (port 5001)", true),
        [5500] = ("Live Server", "VS Code Live Server / static dev server (port 5500)", true),
        [8000] = ("HTTP dev server", "Python http.server / Django / Laravel (port 8000)", true),
        [8001] = ("HTTP dev server", "Secondary HTTP dev server (port 8001)", true),
        [8080] = ("HTTP server / proxy", "HTTP app server, proxy or Jenkins (port 8080)", true),
        [8081] = ("HTTP server", "Secondary HTTP server (port 8081)", true),
        [8443] = ("HTTPS server", "HTTPS app server (port 8443)", true),
        [8888] = ("HTTP server", "Jupyter / HTTP server (port 8888)", true),
        [5432] = ("PostgreSQL", "PostgreSQL database server (port 5432)", false),
        [3306] = ("MySQL / MariaDB", "MySQL or MariaDB database server (port 3306)", false),
        [6379] = ("Redis", "Redis in-memory data store (port 6379)", false),
        [27017] = ("MongoDB", "MongoDB database server (port 27017)", false),
        [9200] = ("Elasticsearch", "Elasticsearch HTTP API (port 9200)", true),
        [15672] = ("RabbitMQ manager", "RabbitMQ management UI (port 15672)", true),
        [22] = ("SSH server", "OpenSSH server listening (port 22)", false),
        [3389] = ("Remote Desktop", "Windows Remote Desktop (RDP, port 3389)", false),
        [5900] = ("VNC", "VNC remote desktop (port 5900)", false),
        [80] = ("HTTP", "Local HTTP web server (port 80)", true),
        [443] = ("HTTPS", "Local HTTPS web server (port 443)", true),
        [135] = ("RPC", "Windows RPC endpoint mapper (system service)", false),
        [139] = ("NetBIOS", "Windows NetBIOS session service (system)", false),
        [445] = ("SMB", "Windows file sharing / SMB (system)", false),
        [5040] = ("Windows", "Windows system service (port 5040)", false),
        [7680] = ("Delivery Optimization", "Windows Delivery Optimization (system)", false),
        [5357] = ("WSDAPI", "Web Services for Devices (system)", false),
        [5353] = ("mDNS", "Multicast DNS responder (system)", false),
    };

    public static (string Service, string Description, bool Http) Describe(int port)
    {
        if (KnownPorts.TryGetValue(port, out var known)) return known;
        if (port is >= 49152 and <= 65535) return ($"Dynamic port {port}", $"Ephemeral / registered listener on port {port}", false);
        if (port < 1024) return ($"System port {port}", $"Well-known system listener on port {port}", false);
        return ($"Local service :{port}", $"Listening service on port {port}", false);
    }
}
