using System.Net;
using System.Net.NetworkInformation;
using Microsoft.AspNetCore.HttpOverrides;

namespace HospitalMS.Web.Infrastructure;

/// <summary>
/// Accepts X-Forwarded-For and X-Forwarded-Proto only from the reverse proxy named by
/// <c>ForwardedHeaders:TrustedProxy</c>: an IP address, or <c>gateway</c> for a proxy that runs on
/// the Docker host, whose connections reach the container from its default gateway.
/// Without the setting the headers are ignored.
/// </summary>
public static class TrustedProxyExtensions
{
    public const string SettingName = "ForwardedHeaders:TrustedProxy";
    private const string Gateway = "gateway";

    public static WebApplication UseTrustedProxyHeaders(this WebApplication app)
    {
        var setting = app.Configuration[SettingName];
        if (string.IsNullOrWhiteSpace(setting))
        {
            return app;
        }

        var options = new ForwardedHeadersOptions
        {
            ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto,
            ForwardLimit = 1
        };
        options.KnownIPNetworks.Clear();
        options.KnownProxies.Clear();
        foreach (var address in ResolveProxies(setting.Trim()))
        {
            options.KnownProxies.Add(address);
        }

        app.UseForwardedHeaders(options);
        return app;
    }

    private static IReadOnlyCollection<IPAddress> ResolveProxies(string setting)
    {
        if (!setting.Equals(Gateway, StringComparison.OrdinalIgnoreCase))
        {
            return IPAddress.TryParse(setting, out var address)
                ? [address]
                : throw new InvalidOperationException($"{SettingName} must be an IP address or '{Gateway}'.");
        }

        var gateways = NetworkInterface.GetAllNetworkInterfaces()
            .Where(nic => nic.OperationalStatus == OperationalStatus.Up)
            .SelectMany(nic => nic.GetIPProperties().GatewayAddresses)
            .Select(gateway => gateway.Address)
            .Distinct()
            .ToArray();

        // An empty list would make the middleware trust every sender, so refuse to start instead.
        return gateways.Length > 0
            ? gateways
            : throw new InvalidOperationException($"{SettingName} is '{Gateway}', but no default gateway was found.");
    }
}
