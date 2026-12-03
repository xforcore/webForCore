<%@ Page Language="C#" Async="true" %>
<script runat="server">
    // #252: HttpResponse.ClientDisconnectedToken, IIS's integrated-pipeline token that a client's disconnect cancels.
    // ASP.NET Boilerplate passes it to every Entity Framework query; it threw PlatformNotSupportedException.
    // No query: whether it's available. ?wait=1: waits on it (15 s at most) and records whether the disconnect canceled
    // it. ?status=1: that record.
    static string waited = "none";

    protected void Page_Load(object sender, EventArgs e)
    {
        Response.ContentType = "text/plain";
        if (Request.QueryString["status"] == "1")
        {
            Response.Write("waited: " + waited);
            return;
        }
        System.Threading.CancellationToken token;
        try
        {
            token = Response.ClientDisconnectedToken;
        }
        catch (Exception x)
        {
            Response.Write("token: " + x.GetType().Name);
            return;
        }
        if (Request.QueryString["wait"] == "1")
        {
            waited = "waiting";
            RegisterAsyncTask(new PageAsyncTask(async () =>
            {
                try
                {
                    await System.Threading.Tasks.Task.Delay(15000, token);
                    waited = "not canceled";
                }
                catch (OperationCanceledException)
                {
                    waited = "canceled";
                }
            }));
            return;
        }
        Response.Write("token: available; can be canceled: " + token.CanBeCanceled + "; canceled: " + token.IsCancellationRequested);
    }
</script>
