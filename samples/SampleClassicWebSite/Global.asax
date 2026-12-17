<%@ Application Language="C#" %>
<%@ Import Namespace="CiplNew.BugTracking" %>
<script runat="server">
    void Application_Start()
    {
        BugTrack.Initialize();
    }

    void Application_Error()
    {
        BugTrack.Capture(Server.GetLastError());
    }
</script>
