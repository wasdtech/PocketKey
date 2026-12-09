using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Reflection;

/// <summary>
/// Causas comuns de o celular não achar o PC, que o receptor não enxerga sozinho: a rede marcada como Pública
/// (o Windows bloqueia conexões de entrada nela) e o Firewall barrando o PocketKey, o que acontece quando alguém
/// clica em Cancelar no aviso do Firewall na primeira vez. Consulta só leitura, por COM, sem precisar de administrador.
/// </summary>
internal static class NetworkCheck
{
    internal enum Problem { None, PublicNetwork, FirewallBlocked }

    private const int CategoryPublic = 0, CategoryPrivate = 1, CategoryDomain = 2;

    internal static Problem Inspect(IPAddress address, string application)
    {
        int category = -1;
        try { category = CategoryOf(address); }
        catch (Exception error) { Debug.WriteLine(error); }
        try
        {
            if (FirewallBlocks(application, category)) return Problem.FirewallBlocked;
        }
        catch (Exception error) { Debug.WriteLine(error); }
        return category == CategoryPublic ? Problem.PublicNetwork : Problem.None;
    }

    /// <summary>Categoria da rede do adaptador que tem o endereço: 0 Pública, 1 Privada, 2 Domínio, -1 desconhecida.</summary>
    private static int CategoryOf(IPAddress address)
    {
        Guid adapter = Guid.Empty;
        foreach (var item in NetworkInterface.GetAllNetworkInterfaces())
            foreach (var unicast in item.GetIPProperties().UnicastAddresses)
                if (unicast.Address.Equals(address)) adapter = new Guid(item.Id);
        if (adapter == Guid.Empty) return -1;
        Type type = Type.GetTypeFromCLSID(new Guid("DCB00C01-570F-4A9B-8D69-199FDBA5723B"));
        object manager = Activator.CreateInstance(type);
        foreach (object connection in (IEnumerable)Call(manager, "GetNetworkConnections"))
        {
            if ((Guid)Call(connection, "GetAdapterId") != adapter) continue;
            return Convert.ToInt32(Call(Call(connection, "GetNetwork"), "GetCategory"));
        }
        return -1;
    }

    /// <summary>
    /// Verdadeiro se o Firewall do Windows, ligado no perfil dessa rede, tem uma regra de bloqueio de entrada para o
    /// PocketKey, ou não tem nenhuma regra de entrada que o permita (pelo programa ou pela porta).
    /// </summary>
    private static bool FirewallBlocks(string application, int category)
    {
        int profile = category == CategoryDomain ? 1 : category == CategoryPrivate ? 2 : category == CategoryPublic ? 4 : 7;
        object policy = Activator.CreateInstance(Type.GetTypeFromProgID("HNetCfg.FwPolicy2"));
        bool enabled = false;
        foreach (int bit in new[] { 1, 2, 4 })
            if ((profile & bit) != 0 && (bool)Property(policy, "FirewallEnabled", bit)) enabled = true;
        if (!enabled) return false;
        string target = Path.GetFullPath(application);
        bool allowed = false;
        foreach (object rule in (IEnumerable)Property(policy, "Rules"))
        {
            if (Convert.ToInt32(Property(rule, "Direction")) != 1 || !(bool)Property(rule, "Enabled")) continue;
            if ((Convert.ToInt32(Property(rule, "Profiles")) & profile) == 0) continue;
            string program = Property(rule, "ApplicationName") as string;
            string ports = Property(rule, "LocalPorts") as string;
            bool ours = !string.IsNullOrEmpty(program) && SamePath(program, target);
            bool port = string.IsNullOrEmpty(program) && ports != null && Array.IndexOf(ports.Split(','), "39483") >= 0 /* Receiver.Port */;
            if (!ours && !port) continue;
            if (Convert.ToInt32(Property(rule, "Action")) == 0) { if (ours) return true; }
            else allowed = true;
        }
        return !allowed;
    }

    private static bool SamePath(string program, string target)
    {
        try { return string.Equals(Path.GetFullPath(Environment.ExpandEnvironmentVariables(program)), target, StringComparison.OrdinalIgnoreCase); }
        catch (ArgumentException) { return false; }
        catch (NotSupportedException) { return false; }
    }

    private static object Call(object target, string method)
    {
        return target.GetType().InvokeMember(method, BindingFlags.InvokeMethod, null, target, null);
    }

    private static object Property(object target, string name, params object[] arguments)
    {
        return target.GetType().InvokeMember(name, BindingFlags.GetProperty, null, target, arguments);
    }
}
