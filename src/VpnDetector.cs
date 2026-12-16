using System;
using System.Net.NetworkInformation;

namespace ZapretHappTray
{
    internal sealed class VpnAdapterInfo
    {
        public string Name;
        public string Description;

        public string Display
        {
            get
            {
                if (!string.IsNullOrEmpty(Name) && !string.IsNullOrEmpty(Description))
                {
                    return Name + " (" + Description + ")";
                }
                if (!string.IsNullOrEmpty(Name))
                {
                    return Name;
                }
                return Description ?? string.Empty;
            }
        }
    }

    internal static class VpnDetector
    {
        // Case-insensitive substrings found in names or descriptions of VPN tunnel adapters.
        private static readonly string[] Keywords = new string[]
        {
            "happ-",
            "amnezia",
            "wireguard",
            "wintun",
            "tap-windows",
            "openvpn",
            "nordlynx",
            "nordvpn",
            "protonvpn",
            "proton vpn",
            "mullvad",
            "surfshark",
            "expressvpn",
            "tunnelbear",
            "windscribe",
            "cyberghost",
            "vyprvpn",
            "hide.me",
            "private internet access",
            "pia vpn",
            "anyconnect",
            "globalprotect",
            "fortissl",
            "fortinet",
            "openconnect",
            "softether",
            "cloudflare warp",
            "cloudflarewarp",
            "warp",
            "outline",
            "hamachi",
            "check point",
            "checkpoint",
            "zscaler",
            "sonicwall",
            "vpn client adapter",
            "vpn - vpn client"
        };

        // Always-on virtual LAN/mesh adapters that should not be treated as a VPN tunnel.
        private static readonly string[] Exclusions = new string[]
        {
            "radmin",
            "zerotier",
            "tailscale",
            "hyper-v",
            "vethernet",
            "virtualbox",
            "vmware",
            "bluetooth",
            "teredo",
            "isatap",
            "loopback",
            "pseudo-interface",
            "npcap",
            "wireshark",
            "docker"
        };

        public static VpnAdapterInfo FindActive()
        {
            NetworkInterface[] interfaces = NetworkInterface.GetAllNetworkInterfaces();
            foreach (NetworkInterface nic in interfaces)
            {
                if (nic.OperationalStatus != OperationalStatus.Up)
                {
                    continue;
                }
                if (!IsVpnAdapter(nic.Name, nic.Description))
                {
                    continue;
                }
                VpnAdapterInfo info = new VpnAdapterInfo();
                info.Name = nic.Name ?? string.Empty;
                info.Description = nic.Description ?? string.Empty;
                return info;
            }
            return null;
        }

        internal static bool IsVpnAdapter(string name, string description)
        {
            string combined = ((name ?? string.Empty) + " | " + (description ?? string.Empty)).ToLowerInvariant();
            for (int i = 0; i < Exclusions.Length; i++)
            {
                if (combined.IndexOf(Exclusions[i], StringComparison.Ordinal) >= 0)
                {
                    return false;
                }
            }
            for (int i = 0; i < Keywords.Length; i++)
            {
                if (combined.IndexOf(Keywords[i], StringComparison.Ordinal) >= 0)
                {
                    return true;
                }
            }
            return false;
        }
    }
}
