using System.Web;

namespace HostSample
{
    // A managed module registered the integrated-mode way, in Web.config's <system.webServer><modules>, by a type name
    // without its assembly, as applications' web.configs list theirs. It does nothing.
    public class HostModule : IHttpModule
    {
        public void Init(HttpApplication context)
        {
        }

        public void Dispose()
        {
        }
    }
}
