<%@ Page Language="C#" %>
<script runat="server">
    // #255: the uri section, which the site's web.config declares again as .NET Framework's machine.config does, read back.
    protected void Page_Load(object sender, EventArgs e)
    {
        Response.ContentType = "text/plain";
        var section = System.Configuration.ConfigurationManager.GetSection("uri");
        Response.Write("section: " + (section == null ? "null" : section.GetType().FullName) + "\n");
        var uri = section as System.Configuration.UriSection;
        if (uri != null) Response.Write("idn: " + uri.Idn.Enabled + "\n");
    }
</script>
