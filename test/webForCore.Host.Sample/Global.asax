<%@ Application Language="C#" %>
<script runat="server">
    // Whether the bin folder's assemblies were loaded when Application_Start ran (BinOnly.aspx reports it). Applications
    // that find their types among the AppDomain's assemblies at start rely on it: SmartStoreNET registers its
    // administration's routes from SmartStore.Admin, which nothing references.
    public static bool BinOnlyLoadedAtStart;

    void Application_Start(object sender, EventArgs e)
    {
        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            if (assembly.GetName().Name == "HostBinOnly") BinOnlyLoadedAtStart = true;
    }
</script>
