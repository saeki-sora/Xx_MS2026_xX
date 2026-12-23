using System;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace MS2026.GripInputBridge.Diagnostics
{
    /// <summary>このPCのつながっているネットワーク1つ（IPv4）。</summary>
    public struct GripNetworkAdapter
    {
        public string Address;
        public bool IsWireless;

        /// <summary>ルーターなどからアドレスをもらえず、自分で付けた仮のアドレス（169.254.…）。</summary>
        public bool IsSelfAssigned;

        public bool HasGateway;
    }

    /// <summary>このPCのネットワークを調べる（時間がかかることがあるので、メインスレッド以外で呼ぶ）。</summary>
    public static class GripNetworkAdapters
    {
        /// <summary>つながっているネットワークの一覧（外へ出られる物が先）。調べられなければ null。</summary>
        public static List<GripNetworkAdapter> Read()
        {
            var result = new List<GripNetworkAdapter>();
            try
            {
                foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (nic.OperationalStatus != OperationalStatus.Up || nic.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                    {
                        continue;
                    }

                    var properties = nic.GetIPProperties();
                    var hasGateway = false;
                    foreach (var gateway in properties.GatewayAddresses)
                    {
                        hasGateway |= gateway.Address.AddressFamily == AddressFamily.InterNetwork && !gateway.Address.Equals(IPAddress.Any);
                    }

                    foreach (var unicast in properties.UnicastAddresses)
                    {
                        if (unicast.Address.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(unicast.Address))
                        {
                            continue;
                        }

                        var adapter = new GripNetworkAdapter
                        {
                            Address = unicast.Address.ToString(),
                            IsWireless = nic.NetworkInterfaceType == NetworkInterfaceType.Wireless80211,
                            IsSelfAssigned = IsSelfAssigned(unicast.Address),
                            HasGateway = hasGateway
                        };
                        result.Insert(hasGateway ? 0 : result.Count, adapter);
                    }
                }
            }
            catch (Exception)
            {
                return null; // 調べられない環境（権限など）。「つながっていない」とは決めつけない。
            }

            return result;
        }

        public static bool IsSelfAssigned(IPAddress address)
        {
            var bytes = address.GetAddressBytes();
            return bytes.Length == 4 && bytes[0] == 169 && bytes[1] == 254;
        }
    }
}
