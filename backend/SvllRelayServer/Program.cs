// =============================================================================
// SVLL IT Relay Server v1.0
// ASP.NET Core 8 Minimal API — Lightweight fleet sync + ticket relay
//
// Deploy on your office NAS / Server PC:
//   dotnet publish -c Release -o publish
//   dotnet SvllRelayServer.dll --urls "http://0.0.0.0:5000"
//
// Or install as Windows Service:
//   sc create SvllRelay binpath="dotnet C:\svll-relay\SvllRelayServer.dll --urls http://0.0.0.0:5000"
//   sc start SvllRelay
//
// Configure SVLL Admin Workstation: Admin Security Config → Relay Server URL: http://<server-ip>:5000
// =============================================================================

using Microsoft.Data.Sqlite;
using System.Text.Json;
using SvllRelayServer;

var builder = WebApplication.CreateBuilder(args);

// ── Configuration ────────────────────────────────────────────────────────────
// Config is in RelayConfig class below

builder.Host.UseWindowsService();
builder.Logging.AddConsole();
builder.Services.AddSingleton<DatabaseService>();

var app = builder.Build();

// Initialize DB on startup
app.Services.GetRequiredService<DatabaseService>().Initialize();

// ── Middleware: API Key & Admin Session Authentication ────────────────────────
app.Use(async (ctx, next) =>
{
    string path = ctx.Request.Path.Value ?? "";

    // Explicitly public routes required for client onboarding, health probes, and login UI only
    if (path == "/api/health" ||
        path == "/api/version" ||
        path == "/" ||
        path == "/panel" ||
        path == "/panel/login" ||
        path == "/panel/logout" ||
        path.StartsWith("/download/", StringComparison.OrdinalIgnoreCase) ||
        path.StartsWith("/downloads/", StringComparison.OrdinalIgnoreCase) ||
        path.StartsWith("/d/", StringComparison.OrdinalIgnoreCase) ||
        path.StartsWith("/api/agent/", StringComparison.OrdinalIgnoreCase) ||
        path == "/u" ||
        path == "/a" ||
        path == "/user" ||
        path == "/admin" ||
        path == "/user.exe" ||
        path == "/admin.exe" ||
        path == "/user-setup.exe" ||
        path == "/admin-setup.exe" ||
        path == "/user.ps1" ||
        path == "/admin.ps1" ||
        path == "/install" ||
        path == "/install.ps1" ||
        path == "/install-user.ps1" ||
        path == "/install-admin.ps1" ||
        path == "/install-server.ps1")
    {
        await next();
        return;
    }

    // All /panel/api/* routes require authenticated Admin panel session cookie OR X-SVLL-Key
    if (path.StartsWith("/panel/", StringComparison.OrdinalIgnoreCase))
    {
        ctx.Response.Headers["Cache-Control"] = "no-store, no-cache, must-revalidate, max-age=0";
        ctx.Response.Headers["Pragma"] = "no-cache";
        ctx.Response.Headers["X-Frame-Options"] = "DENY";
        ctx.Response.Headers["X-Content-Type-Options"] = "nosniff";
        ctx.Response.Headers["Referrer-Policy"] = "no-referrer";

        if (PanelAuthService.IsAuthorizedPanelRequest(ctx, RelayConfig.ApiKey))
        {
            await next();
            return;
        }

        ctx.Response.StatusCode = 401;
        await ctx.Response.WriteAsync("{\"error\":\"Admin authentication required\"}");
        return;
    }

    string? key = ctx.Request.Headers["X-SVLL-Key"].FirstOrDefault();
    if (key != RelayConfig.ApiKey)
    {
        ctx.Response.StatusCode = 401;
        await ctx.Response.WriteAsync("{\"error\":\"Unauthorized\"}");
        return;
    }
    await next();
});

// ── Web Dashboard Login, Logout & Protected Panel Routes ──────────────────────
app.MapGet("/panel/login", (HttpContext ctx) =>
{
    ctx.Response.Headers["Cache-Control"] = "no-store, no-cache, must-revalidate, max-age=0";
    if (PanelAuthService.IsAuthorizedPanelRequest(ctx, RelayConfig.ApiKey))
        return Results.Redirect("/panel");
    return Results.Content(DashboardHtml.RenderLoginPage(PanelAuthService.GetIdleTimeoutMinutes()), "text/html; charset=utf-8");
});

app.MapPost("/panel/login", async (HttpContext ctx) =>
{
    bool wantsJson = ctx.Request.Headers["Accept"].ToString().Contains("application/json", StringComparison.OrdinalIgnoreCase) && !ctx.Request.HasFormContentType;
    string clientIp = ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown";
    if (PanelAuthService.IsIpLockedOut(clientIp, out int retrySeconds))
    {
        ctx.Response.Headers["Retry-After"] = retrySeconds.ToString();
        if (!wantsJson && ctx.Request.HasFormContentType)
            return Results.Redirect("/panel/login?err=locked");
        return Results.Json(new
        {
            authenticated = false,
            error = $"Too many failed login attempts. Try again in {retrySeconds} seconds."
        }, statusCode: 429);
    }

    string username = "";
    string password = "";

    try
    {
        if (ctx.Request.HasFormContentType)
        {
            var form = await ctx.Request.ReadFormAsync();
            username = form["username"].ToString();
            password = form["password"].ToString();
        }
        else
        {
            wantsJson = true;
            using var doc = await System.Text.Json.JsonDocument.ParseAsync(ctx.Request.Body);
            username = doc.RootElement.TryGetProperty("username", out var uEl) ? (uEl.GetString() ?? "") : "";
            password = doc.RootElement.TryGetProperty("password", out var pEl) ? (pEl.GetString() ?? "") : "";
        }
    }
    catch
    {
        return Results.BadRequest(new { authenticated = false, error = "Invalid login payload" });
    }

    if (!PanelAuthService.ValidateCredentials(username, password, out var session))
    {
        PanelAuthService.RecordLoginFailure(clientIp);
        if (!wantsJson)
            return Results.Redirect("/panel/login?err=1");
        return Results.Json(new { authenticated = false, error = "Invalid Username or Password" }, statusCode: 401);
    }

    PanelAuthService.ClearLoginFailures(clientIp);
    PanelAuthService.SetSessionCookie(ctx, session.Username);
    if (!wantsJson)
        return Results.Redirect("/panel");
    return Results.Ok(new
    {
        authenticated = true,
        username = session.Username,
        role = session.Role,
        isMasterAdmin = session.IsMasterAdmin
    });
});

app.MapPost("/panel/logout", (HttpContext ctx) =>
{
    PanelAuthService.ClearSessionCookie(ctx);
    bool wantsJson = ctx.Request.Headers["Accept"].ToString().Contains("application/json", StringComparison.OrdinalIgnoreCase);
    return wantsJson ? Results.Ok(new { loggedOut = true }) : Results.Redirect("/panel/login");
});

Func<HttpContext, IResult> renderProtectedDashboard = (HttpContext ctx) =>
{
    ctx.Response.Headers["Cache-Control"] = "no-store, no-cache, must-revalidate, max-age=0";
    ctx.Response.Headers["Pragma"] = "no-cache";
    ctx.Response.Headers["X-Frame-Options"] = "DENY";
    ctx.Response.Headers["X-Content-Type-Options"] = "nosniff";
    ctx.Response.Headers["Referrer-Policy"] = "no-referrer";

    int idleMins = PanelAuthService.GetIdleTimeoutMinutes();
    if (!PanelAuthService.IsAuthorizedPanelRequest(ctx, RelayConfig.ApiKey))
    {
        return Results.Content(DashboardHtml.RenderLoginPage(idleMins), "text/html; charset=utf-8");
    }
    return Results.Content(DashboardHtml.Render(idleMins), "text/html; charset=utf-8");
};

app.MapGet("/", renderProtectedDashboard);
app.MapGet("/panel", renderProtectedDashboard);

static bool IsBranchAllowed(string allowedBranches, string? deviceBranch)
{
    if (string.IsNullOrWhiteSpace(allowedBranches) || allowedBranches.Trim() == "*") return true;
    string target = (deviceBranch ?? "").Trim();
    if (string.IsNullOrEmpty(target)) return false;
    foreach (string part in allowedBranches.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
    {
        if (string.Equals(part, target, StringComparison.OrdinalIgnoreCase)) return true;
    }
    return false;
}

app.MapGet("/panel/api/me", (HttpContext ctx) =>
{
    var session = PanelAuthService.GetSessionInfo(ctx, RelayConfig.ApiKey);
    if (session == null) return Results.Unauthorized();
    var cfg = PanelAuthService.GetSecurityConfig();
    return Results.Ok(new
    {
        session.Username,
        session.DisplayName,
        session.Role,
        session.IsMasterAdmin,
        session.CanRemoteControl,
        session.CanEditDevices,
        session.CanManageTickets,
        session.AllowedBranches,
        customization = cfg.Customization ?? new PanelCustomizationSettings(),
        masterUsername = cfg.MasterUsername
    });
});

app.MapGet("/panel/api/fleet", (DatabaseService db, HttpContext ctx) =>
{
    var session = PanelAuthService.GetSessionInfo(ctx, RelayConfig.ApiKey);
    if (session == null) return Results.Unauthorized();

    var devices = db.GetAllDevices();
    var result = new List<DeviceRecord>();
    foreach (var d in devices)
    {
        if ((DateTime.UtcNow - d.LastSeen).TotalMinutes > RelayConfig.OfflineMinutes &&
            d.Status != "SupportRequested")
        {
            d.Status = "Offline";
        }
        if (!session.IsMasterAdmin && !IsBranchAllowed(session.AllowedBranches, d.BranchLocation))
            continue;

        // Protect locked devices and respect operator permissions
        if (d.IsLocked && !session.IsMasterAdmin)
        {
            d.RemotePassword = "";
            d.RemoteId = "";
            d.MeshNodeId = "";
            d.AnyDeskId = "";
        }
        else if (!session.IsMasterAdmin && !session.CanRemoteControl)
        {
            d.RemotePassword = "";
            d.RemoteId = "";
            d.MeshNodeId = "";
            d.AnyDeskId = "";
        }
        result.Add(d);
    }
    var sorted = result
        .OrderBy(d => d.Status == "SupportRequested" ? 0 : d.Status == "Online" ? 1 : 2)
        .ThenBy(d => d.Hostname)
        .ToList();
    return Results.Ok(sorted);
});

app.MapGet("/panel/api/tickets", (DatabaseService db, HttpContext ctx) =>
{
    var session = PanelAuthService.GetSessionInfo(ctx, RelayConfig.ApiKey);
    if (session == null) return Results.Unauthorized();
    var tickets = db.GetAllTickets();
    if (!session.IsMasterAdmin)
    {
        tickets = tickets.Where(t => IsBranchAllowed(session.AllowedBranches, t.BranchLocation)).ToList();
    }
    return Results.Ok(tickets);
});

app.MapPost("/panel/api/ticket/reply", (DatabaseService db, HttpContext ctx, PanelReplyRequest req) =>
{
    var session = PanelAuthService.GetSessionInfo(ctx, RelayConfig.ApiKey);
    if (session == null) return Results.Unauthorized();
    if (!session.IsMasterAdmin && !session.CanManageTickets)
        return Results.Json(new { error = "Your role cannot reply to support tickets." }, statusCode: 403);

    if (string.IsNullOrEmpty(req.CloudTicketId)) return Results.BadRequest("Missing ticket ID");
    bool ok = db.UpdateTicket(req.CloudTicketId, new TicketUpdateRequest
    {
        Status = req.Status ?? "Resolved",
        AdminReply = req.AdminReply,
        AdminNotes = $"Replied via Web Panel ({session.Username}): {req.AdminReply}"
    });
    return ok ? Results.Ok(new { updated = true }) : Results.NotFound();
});

// Device management endpoints for Web Panel & Admin Hub
app.MapPost("/panel/api/device/edit", (DatabaseService db, HttpContext ctx, DeviceEditRequest req) =>
{
    var session = PanelAuthService.GetSessionInfo(ctx, RelayConfig.ApiKey);
    if (session == null) return Results.Unauthorized();
    if (!session.IsMasterAdmin && !session.CanEditDevices)
        return Results.Json(new { error = "Your role does not have permission to edit workstations." }, statusCode: 403);
    if (string.IsNullOrEmpty(req.Hostname)) return Results.BadRequest("Missing hostname");

    var existing = db.GetDevice(req.Hostname);
    if (existing == null) return Results.NotFound();
    if (existing.IsLocked && !session.IsMasterAdmin)
        return Results.Json(new { error = "Device is locked by Master Admin. Only Admin can modify it." }, statusCode: 403);

    bool ok = db.UpdateDeviceDetails(req.Hostname, req.BranchLocation, req.LoggedInUser, req.RemotePassword, req.Notes);
    return ok ? Results.Ok(new { updated = true }) : Results.NotFound();
});

app.MapPost("/panel/api/device/lock", (DatabaseService db, HttpContext ctx, DeviceLockRequest req) =>
{
    if (!PanelAuthService.IsMasterAdminRequest(ctx, RelayConfig.ApiKey))
        return Results.Json(new { error = "Only Master Admin can lock or unlock devices." }, statusCode: 403);
    if (string.IsNullOrWhiteSpace(req.Hostname))
        return Results.BadRequest(new { error = "Hostname is required." });

    var existing = db.GetDevice(req.Hostname);
    if (existing == null) return Results.NotFound(new { error = "Device not found." });

    var session = PanelAuthService.GetSessionInfo(ctx, RelayConfig.ApiKey)!;
    if (req.Locked)
    {
        if (!string.IsNullOrWhiteSpace(req.DevicePassword) && req.DevicePassword.Length < 4)
            return Results.BadRequest(new { error = "Custom device lock password must be at least 4 characters." });
        db.SetDeviceLock(req.Hostname, true, session.Username, req.DevicePassword);
        return Results.Ok(new { locked = true, hostname = req.Hostname });
    }
    else
    {
        if (string.IsNullOrEmpty(req.Password))
            return Results.BadRequest(new { error = "Password is required to unlock this device." });

        bool validCustom = db.VerifyDeviceLockPassword(req.Hostname, req.Password);
        bool validMaster = PanelAuthService.ValidateMasterPassword(req.Password);
        if (!validCustom && !validMaster)
            return Results.Json(new { error = "Invalid device or Master Admin password." }, statusCode: 403);

        db.SetDeviceLock(req.Hostname, false, "", null);
        return Results.Ok(new { locked = false, hostname = req.Hostname });
    }
});

app.MapPost("/panel/api/device/verify-access", (DatabaseService db, HttpContext ctx, DeviceAccessVerifyRequest req) =>
{
    var session = PanelAuthService.GetSessionInfo(ctx, RelayConfig.ApiKey);
    if (session == null) return Results.Unauthorized();
    if (!session.IsMasterAdmin)
        return Results.Json(new { error = "Device is locked to Master Admin only." }, statusCode: 403);
    if (string.IsNullOrWhiteSpace(req.Hostname) || string.IsNullOrEmpty(req.Password))
        return Results.BadRequest(new { error = "Hostname and password are required." });

    var device = db.GetDevice(req.Hostname);
    if (device == null) return Results.NotFound(new { error = "Device not found." });

    bool valid = !device.IsLocked ||
                 db.VerifyDeviceLockPassword(req.Hostname, req.Password) ||
                 PanelAuthService.ValidateMasterPassword(req.Password);
    if (!valid)
        return Results.Json(new { error = "Incorrect password for locked device." }, statusCode: 403);

    return Results.Ok(new
    {
        authorized = true,
        hostname = device.Hostname,
        remoteId = device.RemoteId,
        remotePassword = device.RemotePassword,
        meshNodeId = device.MeshNodeId,
        remoteEngine = device.RemoteEngine
    });
});

app.MapPost("/panel/api/device/delete", (DatabaseService db, HttpContext ctx, DeviceDeleteRequest req) =>
{
    if (!PanelAuthService.IsMasterAdminRequest(ctx, RelayConfig.ApiKey))
        return Results.Json(new { error = "Only Master Admin can remove devices." }, statusCode: 403);
    if (string.IsNullOrEmpty(req.Hostname)) return Results.BadRequest("Missing hostname");
    db.DeleteDevice(req.Hostname);
    return Results.Ok(new { deleted = true });
});

// Master Admin User Management & Role Permissions
app.MapGet("/panel/api/users", (HttpContext ctx) =>
{
    if (!PanelAuthService.IsMasterAdminRequest(ctx, RelayConfig.ApiKey))
        return Results.Json(new { error = "Master Admin access required." }, statusCode: 403);
    return Results.Ok(PanelAuthService.ListUsersSafe());
});

app.MapPost("/panel/api/users", (HttpContext ctx, PanelUserUpsertRequest req) =>
{
    if (!PanelAuthService.IsMasterAdminRequest(ctx, RelayConfig.ApiKey))
        return Results.Json(new { error = "Master Admin access required." }, statusCode: 403);
    var (ok, err) = PanelAuthService.UpsertUser(
        req.Username ?? "",
        req.DisplayName,
        req.Role,
        req.Password,
        req.CanRemoteControl,
        req.CanEditDevices,
        req.CanManageTickets,
        req.AllowedBranches,
        req.Enabled);
    if (!ok) return Results.BadRequest(new { error = err });
    return Results.Ok(new { saved = true, users = PanelAuthService.ListUsersSafe() });
});

app.MapDelete("/panel/api/users/{username}", (HttpContext ctx, string username) =>
{
    if (!PanelAuthService.IsMasterAdminRequest(ctx, RelayConfig.ApiKey))
        return Results.Json(new { error = "Master Admin access required." }, statusCode: 403);
    bool removed = PanelAuthService.DeleteUser(username);
    return removed ? Results.Ok(new { deleted = true }) : Results.NotFound(new { error = "User not found." });
});

// Dedicated Master Admin Remote Agent Removal & Permanent Self-Uninstall Panel APIs
app.MapGet("/panel/api/uninstall/queue", (DatabaseService db, HttpContext ctx) =>
{
    if (!PanelAuthService.IsMasterAdminRequest(ctx, RelayConfig.ApiKey))
        return Results.Json(new { error = "Master Admin access required." }, statusCode: 403);
    return Results.Ok(db.ListPendingUninstalls());
});

app.MapPost("/panel/api/uninstall/request", (DatabaseService db, HttpContext ctx, AgentSelfUninstallRequest req) =>
{
    var session = PanelAuthService.GetSessionInfo(ctx, RelayConfig.ApiKey);
    if (session == null || !session.IsMasterAdmin)
        return Results.Json(new { error = "Master Admin access required." }, statusCode: 403);
    if (string.IsNullOrWhiteSpace(req.Hostname))
        return Results.BadRequest(new { error = "Target computer hostname is required." });
    if (!PanelAuthService.ValidateMasterPassword(req.AdminPassword))
        return Results.Json(new { error = "Master Admin password verification failed." }, statusCode: 403);

    string cleanHost = req.Hostname.Trim();
    var existing = db.GetDevice(cleanHost);
    db.QueueAgentUninstall(
        cleanHost,
        req.TargetUser ?? existing?.LoggedInUser ?? "",
        existing?.BranchLocation ?? "",
        session.Username,
        req.Reason ?? "Removed by Master Admin via Agent Removal Panel");
    db.DeleteDevice(cleanHost);

    app.Logger.LogWarning("REMOTE SELF-UNINSTALL QUEUED: Host={Host} RequestedBy={User}", cleanHost, session.Username);
    return Results.Ok(new
    {
        queued = true,
        hostname = cleanHost,
        status = "Pending"
    });
});

app.MapPost("/panel/api/uninstall/allow-reenroll", (DatabaseService db, HttpContext ctx, AgentAllowReenrollRequest req) =>
{
    if (!PanelAuthService.IsMasterAdminRequest(ctx, RelayConfig.ApiKey))
        return Results.Json(new { error = "Master Admin access required." }, statusCode: 403);
    if (string.IsNullOrWhiteSpace(req.Hostname))
        return Results.BadRequest(new { error = "Hostname is required." });
    if (!string.IsNullOrEmpty(req.AdminPassword) && !PanelAuthService.ValidateMasterPassword(req.AdminPassword))
        return Results.Json(new { error = "Master Admin password verification failed." }, statusCode: 403);

    bool cleared = db.DeletePendingUninstall(req.Hostname.Trim());
    return cleared ? Results.Ok(new { cleared = true }) : Results.NotFound(new { error = "Host not in purge list." });
});

app.MapGet("/panel/api/server/status", (DatabaseService db) =>
{
    var devices = db.GetAllDevices();
    int onlineCount = devices.Count(d => (DateTime.UtcNow - d.LastSeen).TotalMinutes <= RelayConfig.OfflineMinutes);
    var cfg = PanelAuthService.GetSecurityConfig();
    var (userVer, _) = ResolveLatestInstaller("User");
    return Results.Ok(new
    {
        relayVersion = userVer,
        uptimeSeconds = Environment.TickCount64 / 1000,
        deviceCount = devices.Count,
        onlineCount,
        lockedDeviceCount = devices.Count(d => d.IsLocked),
        pendingUninstallCount = db.ListPendingUninstalls().Count,
        ticketCount = db.GetAllTickets().Count,
        idleTimeoutMinutes = cfg.IdleTimeoutMinutes,
        maxFailedAttempts = cfg.MaxFailedAttempts,
        lockoutSeconds = cfg.LockoutSeconds,
        hasCustomPassword = !string.IsNullOrEmpty(cfg.PasswordHash),
        masterUsername = cfg.MasterUsername,
        customization = cfg.Customization ?? new PanelCustomizationSettings()
    });
});

app.MapPost("/panel/api/server/settings", (HttpContext ctx, ServerSettingsUpdateRequest req) =>
{
    if (!PanelAuthService.IsMasterAdminRequest(ctx, RelayConfig.ApiKey))
        return Results.Json(new { error = "Only Master Admin can update server & panel customization settings." }, statusCode: 403);

    if (!string.IsNullOrWhiteSpace(req.NewPassword) && req.NewPassword.Length < 4)
        return Results.BadRequest(new { error = "Password must be at least 4 characters." });

    PanelAuthService.UpdateSettings(
        req.IdleTimeoutMinutes,
        req.MaxFailedAttempts,
        req.LockoutSeconds,
        req.NewPassword,
        req.MasterUsername,
        req.Customization);
    var updated = PanelAuthService.GetSecurityConfig();
    return Results.Ok(new
    {
        updated = true,
        idleTimeoutMinutes = updated.IdleTimeoutMinutes,
        maxFailedAttempts = updated.MaxFailedAttempts,
        lockoutSeconds = updated.LockoutSeconds,
        hasCustomPassword = !string.IsNullOrEmpty(updated.PasswordHash),
        masterUsername = updated.MasterUsername,
        customization = updated.Customization ?? new PanelCustomizationSettings()
    });
});

// Download endpoints (Dynamically resolve latest version from local downloads or release directory)
static (string Version, string FilePath) ResolveLatestInstaller(string edition)
{
    string[] searchDirs = new[]
    {
        @"C:\svll-relay\downloads",
        @"D:\SVLL-WORKSTATION\svll-it-workstation\release"
    };

    string bestVersion = "";
    Version bestParsed = new(0, 0, 0, 0);
    string bestPath = "";

    var versionPattern = new System.Text.RegularExpressions.Regex(
        $@"SVLL-IT-Workstation-(?:v(?<v1>\d+(?:\.\d+)+)-FullOffline-{edition}|{edition}-v(?<v2>\d+(?:\.\d+)+))-Setup\.exe$",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    foreach (string dir in searchDirs)
    {
        if (!Directory.Exists(dir)) continue;

        foreach (string file in Directory.GetFiles(dir, $"*SVLL-IT-Workstation*{edition}*Setup*.exe"))
        {
            string name = Path.GetFileName(file);
            var match = versionPattern.Match(name);
            if (!match.Success) continue;

            string verText = match.Groups["v1"].Success ? match.Groups["v1"].Value : match.Groups["v2"].Value;
            if (!Version.TryParse(verText, out var rawVer)) continue;

            Version normVer = new(
                Math.Max(0, rawVer.Major),
                Math.Max(0, rawVer.Minor),
                Math.Max(0, rawVer.Build),
                Math.Max(0, rawVer.Revision));

            int cmp = normVer.CompareTo(bestParsed);
            // Prefer standard Setup filename over FullOffline when version ties (identical payload)
            bool isStandardName = name.StartsWith($"SVLL-IT-Workstation-{edition}-v", StringComparison.OrdinalIgnoreCase);
            if (cmp > 0 || (cmp == 0 && isStandardName && !Path.GetFileName(bestPath).StartsWith($"SVLL-IT-Workstation-{edition}-v", StringComparison.OrdinalIgnoreCase)))
            {
                bestParsed = normVer;
                bestVersion = verText;
                bestPath = file;
            }
        }
    }

    if (!string.IsNullOrEmpty(bestPath))
    {
        return (bestVersion, bestPath);
    }

    foreach (string dir in searchDirs)
    {
        string unversioned = Path.Combine(dir, $"SVLL-IT-Workstation-{edition}-Setup.exe");
        if (File.Exists(unversioned))
        {
            return ("1.5", unversioned);
        }
    }

    return ("1.5", "");
}

Func<IResult> userDownloadHandler = () =>
{
    var (_, path) = ResolveLatestInstaller("User");
    if (!string.IsNullOrEmpty(path) && File.Exists(path))
        return Results.File(path, "application/octet-stream", Path.GetFileName(path), enableRangeProcessing: true);
    return Results.NotFound();
};

Func<IResult> adminDownloadHandler = () =>
{
    var (_, path) = ResolveLatestInstaller("Admin");
    if (!string.IsNullOrEmpty(path) && File.Exists(path))
        return Results.File(path, "application/octet-stream", Path.GetFileName(path), enableRangeProcessing: true);
    return Results.NotFound();
};

app.MapMethods("/d/u", new[] { "GET", "HEAD" }, userDownloadHandler);
app.MapMethods("/download/user", new[] { "GET", "HEAD" }, userDownloadHandler);
app.MapMethods("/download/user.exe", new[] { "GET", "HEAD" }, userDownloadHandler);
app.MapMethods("/download/user-setup", new[] { "GET", "HEAD" }, userDownloadHandler);
app.MapMethods("/download/user-setup.exe", new[] { "GET", "HEAD" }, userDownloadHandler);
app.MapMethods("/user.exe", new[] { "GET", "HEAD" }, userDownloadHandler);
app.MapMethods("/user-setup.exe", new[] { "GET", "HEAD" }, userDownloadHandler);
app.MapMethods("/api/agent/user-setup", new[] { "GET", "HEAD" }, userDownloadHandler);

app.MapMethods("/d/a", new[] { "GET", "HEAD" }, adminDownloadHandler);
app.MapMethods("/download/admin", new[] { "GET", "HEAD" }, adminDownloadHandler);
app.MapMethods("/download/admin.exe", new[] { "GET", "HEAD" }, adminDownloadHandler);
app.MapMethods("/download/admin-setup", new[] { "GET", "HEAD" }, adminDownloadHandler);
app.MapMethods("/download/admin-setup.exe", new[] { "GET", "HEAD" }, adminDownloadHandler);
app.MapMethods("/admin.exe", new[] { "GET", "HEAD" }, adminDownloadHandler);
app.MapMethods("/admin-setup.exe", new[] { "GET", "HEAD" }, adminDownloadHandler);
app.MapMethods("/api/agent/admin-setup", new[] { "GET", "HEAD" }, adminDownloadHandler);

Func<string, IResult> genericFileDownloadHandler = (string fileName) =>
{
    string safeName = Path.GetFileName(fileName);
    string fullPath = Path.Combine(@"C:\svll-relay\downloads", safeName);
    if (!File.Exists(fullPath))
        fullPath = Path.Combine(@"D:\SVLL-WORKSTATION\svll-it-workstation\release", safeName);
    if (File.Exists(fullPath))
        return Results.File(fullPath, "application/octet-stream", safeName, enableRangeProcessing: true);
    return Results.NotFound();
};

app.MapMethods("/downloads/{fileName}", new[] { "GET", "HEAD" }, genericFileDownloadHandler);
app.MapMethods("/download/{fileName}", new[] { "GET", "HEAD" }, genericFileDownloadHandler);

Func<HttpContext, IResult> meshAgentDownloadHandler = (HttpContext ctx) =>
{
    string[] localCandidates = new[]
    {
        @"C:\svll-relay\downloads\MeshService64.exe",
        @"D:\SVLL-WORKSTATION\svll-it-workstation\src\tools\MeshService64.exe"
    };
    foreach (string localPath in localCandidates)
    {
        if (File.Exists(localPath))
            return Results.File(localPath, "application/octet-stream", "MeshService64.exe", enableRangeProcessing: true);
    }
    string reqHost = ctx.Request.Host.Host ?? "";
    string fallbackUrl = reqHost.EndsWith(".ts.net", StringComparison.OrdinalIgnoreCase)
        ? $"https://{reqHost}/meshagents?id=4"
        : "https://dt-asta.tail1b7972.ts.net/meshagents?id=4";
    return Results.Redirect(fallbackUrl);
};

app.MapMethods("/download/meshagent", new[] { "GET", "HEAD" }, meshAgentDownloadHandler);
app.MapMethods("/d/m", new[] { "GET", "HEAD" }, meshAgentDownloadHandler);

// Direct installer script endpoints with intelligent browser vs PowerShell detection
Func<HttpContext, Task> userScriptHandler = async (HttpContext ctx) =>
{
    string accept = ctx.Request.Headers["Accept"].ToString();
    string userAgent = ctx.Request.Headers["User-Agent"].ToString();
    bool isBrowser = accept.Contains("text/html") && !userAgent.Contains("PowerShell", StringComparison.OrdinalIgnoreCase);

    // If accessed via a browser directly, serve the latest installer EXE download!
    if (isBrowser)
    {
        ctx.Response.Redirect("/download/user");
        return;
    }

    string scriptPath = Path.Combine(AppContext.BaseDirectory, "install-user.ps1");
    if (!File.Exists(scriptPath)) scriptPath = Path.Combine(AppContext.BaseDirectory, "install.ps1");
    if (!File.Exists(scriptPath)) scriptPath = @"D:\SVLL-WORKSTATION\svll-it-workstation\install-user.ps1";
    if (!File.Exists(scriptPath)) scriptPath = @"D:\SVLL-WORKSTATION\svll-it-workstation\install.ps1";
    if (File.Exists(scriptPath))
    {
        ctx.Response.ContentType = "text/plain; charset=utf-8";
        await ctx.Response.SendFileAsync(scriptPath);
    }
    else
    {
        ctx.Response.StatusCode = 404;
        await ctx.Response.WriteAsync("# User installer script not found on relay server.");
    }
};

Func<HttpContext, Task> adminScriptHandler = async (HttpContext ctx) =>
{
    string accept = ctx.Request.Headers["Accept"].ToString();
    string userAgent = ctx.Request.Headers["User-Agent"].ToString();
    bool isBrowser = accept.Contains("text/html") && !userAgent.Contains("PowerShell", StringComparison.OrdinalIgnoreCase);

    // If accessed via a browser directly, serve the latest installer EXE download!
    if (isBrowser)
    {
        ctx.Response.Redirect("/download/admin");
        return;
    }

    string scriptPath = Path.Combine(AppContext.BaseDirectory, "install-admin.ps1");
    if (!File.Exists(scriptPath)) scriptPath = @"D:\SVLL-WORKSTATION\svll-it-workstation\install-admin.ps1";
    if (File.Exists(scriptPath))
    {
        ctx.Response.ContentType = "text/plain; charset=utf-8";
        await ctx.Response.SendFileAsync(scriptPath);
    }
    else
    {
        ctx.Response.StatusCode = 404;
        await ctx.Response.WriteAsync("# Admin installer script not found on relay server.");
    }
};

app.MapMethods("/u", new[] { "GET", "HEAD" }, userScriptHandler);
app.MapMethods("/user", new[] { "GET", "HEAD" }, userScriptHandler);
app.MapMethods("/user.ps1", new[] { "GET", "HEAD" }, userScriptHandler);
app.MapMethods("/install", new[] { "GET", "HEAD" }, userScriptHandler);
app.MapMethods("/install.ps1", new[] { "GET", "HEAD" }, userScriptHandler);
app.MapMethods("/install-user.ps1", new[] { "GET", "HEAD" }, userScriptHandler);

app.MapMethods("/a", new[] { "GET", "HEAD" }, adminScriptHandler);
app.MapMethods("/admin", new[] { "GET", "HEAD" }, adminScriptHandler);
app.MapMethods("/admin.ps1", new[] { "GET", "HEAD" }, adminScriptHandler);
app.MapMethods("/install-admin.ps1", new[] { "GET", "HEAD" }, adminScriptHandler);

app.MapGet("/install-server.ps1", async (HttpContext ctx) =>
{
    string scriptPath = Path.Combine(AppContext.BaseDirectory, "install-server.ps1");
    if (!File.Exists(scriptPath)) scriptPath = @"d:\SVLL-WORKSTATION\svll-it-workstation\install-server.ps1";
    if (File.Exists(scriptPath))
    {
        ctx.Response.ContentType = "text/plain; charset=utf-8";
        await ctx.Response.SendFileAsync(scriptPath);
    }
    else
    {
        ctx.Response.StatusCode = 404;
        await ctx.Response.WriteAsync("# Server installer script not found on relay server.");
    }
});

// ── Health & Version Check ─────────────────────────────────────────────────────────────
app.MapMethods("/api/health", new[] { "GET", "HEAD" }, () => Results.Ok(new
{
    status = "ok",
    server = "SVLL IT Relay Server v1.5",
    timestamp = DateTime.UtcNow,
    uptime = Environment.TickCount64 / 1000 + "s"
}));

app.MapMethods("/api/version", new[] { "GET", "HEAD" }, () =>
{
    var (userVer, userPath) = ResolveLatestInstaller("User");
    var (adminVer, adminPath) = ResolveLatestInstaller("Admin");
    // Keep generic 'version' aligned to baseline User edition so Admin-only updates do not trigger false User updates.
    string overallVer = userVer;

    return Results.Ok(new
    {
        version = overallVer,
        userVersion = userVer,
        adminVersion = adminVer,
        adminUrl = "/download/admin",
        userUrl = "/download/user",
        adminFileName = string.IsNullOrEmpty(adminPath) ? "" : Path.GetFileName(adminPath),
        userFileName = string.IsNullOrEmpty(userPath) ? "" : Path.GetFileName(userPath),
        adminScriptUrl = "/a",
        userScriptUrl = "/u",
        publishedAt = File.Exists(userPath) ? File.GetLastWriteTimeUtc(userPath) : DateTime.UtcNow
    });
});

// ── LibreSpeed LAN Benchmark Endpoints (Intranet Speedtest) ──────────────────
app.MapMethods("/speedtest/empty", new[] { "GET", "HEAD", "POST" }, async (HttpContext ctx) =>
{
    ctx.Response.Headers["Cache-Control"] = "no-store, no-cache, must-revalidate, max-age=0";
    if (string.Equals(ctx.Request.Method, "POST", StringComparison.OrdinalIgnoreCase))
    {
        // Drain uploaded payload efficiently without buffering in memory
        byte[] scratch = new byte[65536];
        while (await ctx.Request.Body.ReadAsync(scratch, 0, scratch.Length, ctx.RequestAborted) > 0) { }
    }
    return Results.Ok();
});

app.MapGet("/speedtest/garbage", async (HttpContext ctx) =>
{
    int ckSize = 25;
    if (int.TryParse(ctx.Request.Query["ckSize"], out int requested))
        ckSize = Math.Clamp(requested, 1, 100);

    ctx.Response.ContentType = "application/octet-stream";
    ctx.Response.Headers["Cache-Control"] = "no-store, no-cache, must-revalidate, max-age=0";
    ctx.Response.Headers["Content-Disposition"] = "attachment; filename=random.dat";

    byte[] block = new byte[1024 * 1024];
    Random.Shared.NextBytes(block);
    for (int i = 0; i < ckSize; i++)
    {
        if (ctx.RequestAborted.IsCancellationRequested) break;
        await ctx.Response.Body.WriteAsync(block, 0, block.Length, ctx.RequestAborted);
    }
});

app.MapGet("/speedtest/getIP", (HttpContext ctx) =>
{
    string ip = ctx.Connection.RemoteIpAddress?.MapToIPv4().ToString() ?? "127.0.0.1";
    return Results.Ok(new
    {
        processedString = $"{ip} - SVLL Intranet Backbone (192.168.10.222)",
        rawIspInfo = new { ip, org = "Shree Vasu Logistics LAN", city = "Head Office" }
    });
});

// ── Heartbeat ────────────────────────────────────────────────────────────────
app.MapPost("/api/heartbeat", async (DatabaseService db, HttpContext ctx) =>
{
    try
    {
        var device = await ctx.Request.ReadFromJsonAsync<DeviceRecord>();
        if (device == null || string.IsNullOrEmpty(device.Hostname))
            return Results.BadRequest("Invalid device data");

        var pendingUninstall = db.GetPendingUninstall(device.Hostname);
        if (pendingUninstall != null)
        {
            db.DeleteDevice(device.Hostname);
            db.MarkUninstallDelivered(device.Hostname);
            app.Logger.LogWarning("Heartbeat BLOCKED (Pending/Completed self-uninstall): {Host}", device.Hostname);
            return Results.Ok(new
            {
                registered = false,
                purged = true,
                serverTime = DateTime.UtcNow,
                command = "self-uninstall-purge"
            });
        }

        device.LastSeen = DateTime.UtcNow;
        device.Status = "Online";
        db.UpsertDevice(device);

        app.Logger.LogInformation("Heartbeat: {Host} ({IP}) UltraRemoteId:{RemoteId}",
            device.Hostname, device.IpAddress, device.RemoteId);

        // Self-Healing Zero-Touch Remote Provisioning (User workstations only; never provision agents onto Admin hosts):
        string? command = null;
        if (!string.Equals(device.RemoteEngine, "AdminProtected", StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrEmpty(device.RemoteId))
            {
                command = "provision-ultra-remote";
            }
            else if (!device.MeshAgentRunning)
            {
                command = "provision-mesh-agent";
            }
        }

        return Results.Ok(new { registered = true, serverTime = DateTime.UtcNow, command });
    }
    catch (Exception ex)
    {
        return Results.Problem(ex.Message);
    }
});

// ── Agent Self-Uninstall Acknowledgement ─────────────────────────────────────
app.MapPost("/api/agent/uninstall-ack", async (DatabaseService db, HttpContext ctx) =>
{
    string? key = ctx.Request.Headers["X-SVLL-Key"].FirstOrDefault();
    if (!string.Equals(key, RelayConfig.ApiKey, StringComparison.Ordinal))
        return Results.Unauthorized();
    try
    {
        var ack = await ctx.Request.ReadFromJsonAsync<AgentUninstallAckRequest>();
        if (ack == null || string.IsNullOrWhiteSpace(ack.Hostname))
            return Results.BadRequest("Missing hostname");
        db.MarkUninstallCompleted(ack.Hostname.Trim(), ack.Details);
        db.DeleteDevice(ack.Hostname.Trim());
        app.Logger.LogWarning("SELF-UNINSTALL ACKNOWLEDGED: Host={Host} Details={Details}", ack.Hostname, ack.Details);
        return Results.Ok(new { acknowledged = true });
    }
    catch (Exception ex)
    {
        return Results.Problem(ex.Message);
    }
});

// ── Fleet List ───────────────────────────────────────────────────────────────
app.MapGet("/api/fleet", (DatabaseService db) =>
{
    var devices = db.GetAllDevices();
    // Mark devices as offline if last heartbeat was >N minutes ago
    foreach (var d in devices)
    {
        if ((DateTime.UtcNow - d.LastSeen).TotalMinutes > RelayConfig.OfflineMinutes &&
            d.Status != "SupportRequested")
        {
            d.Status = "Offline";
        }
    }
    // Sort: SupportRequested first, then Online, then Offline; alpha by hostname
    devices = devices
        .OrderBy(d => d.Status == "SupportRequested" ? 0 : d.Status == "Online" ? 1 : 2)
        .ThenBy(d => d.Hostname)
        .ToList();
    return Results.Ok(devices);
});

// ── Submit Ticket ─────────────────────────────────────────────────────────────
Func<DatabaseService, HttpContext, Task<IResult>> submitTicketHandler = async (DatabaseService db, HttpContext ctx) =>
{
    try
    {
        var ticket = await ctx.Request.ReadFromJsonAsync<TicketRecord>();
        if (ticket == null || string.IsNullOrEmpty(ticket.Title))
            return Results.BadRequest("Invalid ticket");

        string cloudId = db.InsertTicket(ticket);
        app.Logger.LogInformation("New Ticket: [{CloudId}] {Title} from {Host} (Priority: {Priority})",
            cloudId, ticket.Title, ticket.Hostname, ticket.Priority);

        return Results.Ok(new { cloudTicketId = cloudId, ticketId = cloudId, id = cloudId });
    }
    catch (Exception ex)
    {
        return Results.Problem(ex.Message);
    }
};

app.MapPost("/api/ticket", submitTicketHandler);
app.MapPost("/api/tickets", submitTicketHandler);

// ── Get All Tickets (Admin) ───────────────────────────────────────────────────
app.MapGet("/api/tickets", (DatabaseService db) =>
{
    var tickets = db.GetAllTickets();
    return Results.Ok(tickets);
});

// ── Get Specific Ticket ───────────────────────────────────────────────────────
app.MapGet("/api/ticket/{cloudTicketId}", (DatabaseService db, string cloudTicketId) =>
{
    var ticket = db.GetTicket(cloudTicketId);
    return ticket != null ? Results.Ok(ticket) : Results.NotFound();
});

// ── Get Ticket Reply (User polls for admin reply) ─────────────────────────────
app.MapGet("/api/ticket/{cloudTicketId}/reply", (DatabaseService db, string cloudTicketId) =>
{
    var ticket = db.GetTicket(cloudTicketId);
    if (ticket == null) return Results.NotFound();
    if (string.IsNullOrEmpty(ticket.AdminReply)) return Results.NoContent();
    return Results.Ok(ticket);
});

// ── Resolve Ticket + Send Reply (Admin) ──────────────────────────────────────
Func<DatabaseService, string, HttpContext, Task<IResult>> updateTicketHandler = async (DatabaseService db, string cloudTicketId, HttpContext ctx) =>
{
    try
    {
        var update = await ctx.Request.ReadFromJsonAsync<TicketUpdateRequest>();
        if (update == null) return Results.BadRequest("Invalid update");

        bool ok = db.UpdateTicket(cloudTicketId, update);
        if (!ok) return Results.NotFound();

        app.Logger.LogInformation("Ticket [{CloudId}] updated: Status={Status}, Reply sent: {HasReply}",
            cloudTicketId, update.Status, !string.IsNullOrEmpty(update.AdminReply));

        return Results.Ok(new { updated = true, status = update.Status });
    }
    catch (Exception ex)
    {
        return Results.Problem(ex.Message);
    }
};

app.MapMethods("/api/ticket/{cloudTicketId}", ["PATCH", "POST", "PUT"], updateTicketHandler);
app.MapMethods("/api/tickets/{cloudTicketId}", ["PATCH", "POST", "PUT"], updateTicketHandler);
app.MapMethods("/api/tickets/{cloudTicketId}/resolve", ["POST", "PATCH"], updateTicketHandler);

// ── Delete Device (housekeeping) ──────────────────────────────────────────────
app.MapDelete("/api/device/{hostname}", (DatabaseService db, string hostname) =>
{
    db.DeleteDevice(hostname);
    return Results.Ok();
});

app.Logger.LogInformation("=======================================================");
app.Logger.LogInformation("  SVLL IT Relay Server v1.0 - Starting");
app.Logger.LogInformation("  API Key: {Key}", RelayConfig.ApiKey[..8] + "...");
app.Logger.LogInformation("  Database: {Db}", Path.GetFullPath(RelayConfig.DbPath));
app.Logger.LogInformation("=======================================================");

app.Run();

// =============================================================================
// DATABASE SERVICE
// =============================================================================

public static class RelayConfig
{
    public const string ApiKey = "SVLL-RELAY-KEY-2026-KUNAL";
    public const string DbPath = "svll_relay.db";
    public const int OfflineMinutes = 5;
}

public class DatabaseService
{
    private readonly string _connectionString = $"Data Source={RelayConfig.DbPath}";

    public void Initialize()
    {
        using var conn = GetConnection();
        conn.Open();

        // Devices table
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS Devices (
                Hostname TEXT PRIMARY KEY,
                Id TEXT,
                IpAddress TEXT,
                MacAddress TEXT,
                SerialNumber TEXT,
                BranchLocation TEXT,
                LoggedInUser TEXT,
                AnyDeskId TEXT,
                AnyDeskInstalled INTEGER,
                RdpEnabled INTEGER,
                Status TEXT,
                SupportRequestMessage TEXT,
                CpuLoadPercent REAL,
                RamUsagePercent REAL,
                DiskFreePercent REAL,
                OsVersion TEXT,
                OsBuild TEXT,
                MeshNodeId TEXT,
                MeshAgentRunning INTEGER,
                LastSeen TEXT,
                RemoteId TEXT,
                RemotePassword TEXT,
                RemoteEngine TEXT,
                AgentEngine TEXT,
                MonitorCount INTEGER,
                UptimeSeconds INTEGER,
                AppVersion TEXT
            );

            CREATE TABLE IF NOT EXISTS Tickets (
                CloudTicketId TEXT PRIMARY KEY,
                TicketId TEXT,
                Title TEXT,
                Description TEXT,
                Category TEXT,
                Priority TEXT,
                Status TEXT,
                CreatedAt TEXT,
                UpdatedAt TEXT,
                CreatedBy TEXT,
                UserContact TEXT,
                BranchLocation TEXT,
                Hostname TEXT,
                IpAddress TEXT,
                AnyDeskId TEXT,
                AttachedDiagnosticsJson TEXT,
                AiTriageTranscript TEXT,
                AdminNotes TEXT,
                AdminReply TEXT,
                AdminReplyAt TEXT,
                AssignedTechnician TEXT,
                FiledViaAi INTEGER
            );
            CREATE TABLE IF NOT EXISTS PendingAgentUninstalls (
                Hostname TEXT PRIMARY KEY,
                TargetUser TEXT,
                BranchLocation TEXT,
                RequestedBy TEXT,
                RequestedAtUtc TEXT,
                CommandDeliveredAtUtc TEXT,
                CompletedAtUtc TEXT,
                Status TEXT,
                Notes TEXT
            );
            """;
        cmd.ExecuteNonQuery();

        // Schema migrations for existing databases
        try { using var m = conn.CreateCommand(); m.CommandText = "ALTER TABLE Devices ADD COLUMN RemoteId TEXT;"; m.ExecuteNonQuery(); } catch { }
        try { using var m = conn.CreateCommand(); m.CommandText = "ALTER TABLE Devices ADD COLUMN RemotePassword TEXT;"; m.ExecuteNonQuery(); } catch { }
        try { using var m = conn.CreateCommand(); m.CommandText = "ALTER TABLE Devices ADD COLUMN RemoteEngine TEXT;"; m.ExecuteNonQuery(); } catch { }
        try { using var m = conn.CreateCommand(); m.CommandText = "ALTER TABLE Devices ADD COLUMN AgentEngine TEXT;"; m.ExecuteNonQuery(); } catch { }
        try { using var m = conn.CreateCommand(); m.CommandText = "ALTER TABLE Devices ADD COLUMN MonitorCount INTEGER;"; m.ExecuteNonQuery(); } catch { }
        try { using var m = conn.CreateCommand(); m.CommandText = "ALTER TABLE Devices ADD COLUMN UptimeSeconds INTEGER;"; m.ExecuteNonQuery(); } catch { }
        try { using var m = conn.CreateCommand(); m.CommandText = "ALTER TABLE Devices ADD COLUMN AppVersion TEXT;"; m.ExecuteNonQuery(); } catch { }
        try { using var m = conn.CreateCommand(); m.CommandText = "ALTER TABLE Devices ADD COLUMN IsLocked INTEGER DEFAULT 0;"; m.ExecuteNonQuery(); } catch { }
        try { using var m = conn.CreateCommand(); m.CommandText = "ALTER TABLE Devices ADD COLUMN LockedBy TEXT;"; m.ExecuteNonQuery(); } catch { }
        try { using var m = conn.CreateCommand(); m.CommandText = "ALTER TABLE Devices ADD COLUMN LockedAtUtc TEXT;"; m.ExecuteNonQuery(); } catch { }
        try { using var m = conn.CreateCommand(); m.CommandText = "ALTER TABLE Devices ADD COLUMN LockPasswordHash TEXT;"; m.ExecuteNonQuery(); } catch { }
        try { using var m = conn.CreateCommand(); m.CommandText = "ALTER TABLE Devices ADD COLUMN LockPasswordSalt TEXT;"; m.ExecuteNonQuery(); } catch { }
    }

    public void UpsertDevice(DeviceRecord d)
    {
        using var conn = GetConnection();
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO Devices (Hostname,Id,IpAddress,MacAddress,SerialNumber,BranchLocation,LoggedInUser,
                AnyDeskId,AnyDeskInstalled,RdpEnabled,Status,SupportRequestMessage,CpuLoadPercent,
                RamUsagePercent,DiskFreePercent,OsVersion,OsBuild,MeshNodeId,MeshAgentRunning,LastSeen,
                RemoteId,RemotePassword,RemoteEngine,AgentEngine,MonitorCount,UptimeSeconds,AppVersion)
            VALUES ($Hostname,$Id,$IpAddress,$MacAddress,$SerialNumber,$BranchLocation,$LoggedInUser,
                $AnyDeskId,$AnyDeskInstalled,$RdpEnabled,$Status,$SupportRequestMessage,$CpuLoadPercent,
                $RamUsagePercent,$DiskFreePercent,$OsVersion,$OsBuild,$MeshNodeId,$MeshAgentRunning,$LastSeen,
                $RemoteId,$RemotePassword,$RemoteEngine,$AgentEngine,$MonitorCount,$UptimeSeconds,$AppVersion)
            ON CONFLICT(Hostname) DO UPDATE SET
                Id=$Id, IpAddress=$IpAddress, MacAddress=$MacAddress, SerialNumber=$SerialNumber,
                BranchLocation=$BranchLocation, LoggedInUser=$LoggedInUser, AnyDeskId=$AnyDeskId,
                AnyDeskInstalled=$AnyDeskInstalled, RdpEnabled=$RdpEnabled, Status=$Status,
                SupportRequestMessage=$SupportRequestMessage, CpuLoadPercent=$CpuLoadPercent,
                RamUsagePercent=$RamUsagePercent, DiskFreePercent=$DiskFreePercent, OsVersion=$OsVersion,
                OsBuild=$OsBuild, MeshNodeId=$MeshNodeId, MeshAgentRunning=$MeshAgentRunning, LastSeen=$LastSeen,
                RemoteId=$RemoteId, RemotePassword=$RemotePassword, RemoteEngine=$RemoteEngine,
                AgentEngine=$AgentEngine, MonitorCount=$MonitorCount, UptimeSeconds=$UptimeSeconds, AppVersion=$AppVersion;
            """;
        cmd.Parameters.AddWithValue("$Hostname", d.Hostname);
        cmd.Parameters.AddWithValue("$Id", d.Id ?? "");
        cmd.Parameters.AddWithValue("$IpAddress", d.IpAddress ?? "");
        cmd.Parameters.AddWithValue("$MacAddress", d.MacAddress ?? "");
        cmd.Parameters.AddWithValue("$SerialNumber", d.SerialNumber ?? "");
        cmd.Parameters.AddWithValue("$BranchLocation", d.BranchLocation ?? "");
        cmd.Parameters.AddWithValue("$LoggedInUser", d.LoggedInUser ?? "");
        cmd.Parameters.AddWithValue("$AnyDeskId", d.AnyDeskId ?? "");
        cmd.Parameters.AddWithValue("$AnyDeskInstalled", d.AnyDeskInstalled ? 1 : 0);
        cmd.Parameters.AddWithValue("$RdpEnabled", d.RdpEnabled ? 1 : 0);
        cmd.Parameters.AddWithValue("$Status", d.Status ?? "Online");
        cmd.Parameters.AddWithValue("$SupportRequestMessage", d.SupportRequestMessage ?? "");
        cmd.Parameters.AddWithValue("$CpuLoadPercent", d.CpuLoadPercent);
        cmd.Parameters.AddWithValue("$RamUsagePercent", d.RamUsagePercent);
        cmd.Parameters.AddWithValue("$DiskFreePercent", d.DiskFreePercent);
        cmd.Parameters.AddWithValue("$OsVersion", d.OsVersion ?? "");
        cmd.Parameters.AddWithValue("$OsBuild", d.OsBuild ?? "");
        cmd.Parameters.AddWithValue("$MeshNodeId", d.MeshNodeId ?? "");
        cmd.Parameters.AddWithValue("$MeshAgentRunning", d.MeshAgentRunning ? 1 : 0);
        cmd.Parameters.AddWithValue("$LastSeen", d.LastSeen.ToString("O"));
        cmd.Parameters.AddWithValue("$RemoteId", d.RemoteId ?? "");
        cmd.Parameters.AddWithValue("$RemotePassword", d.RemotePassword ?? "");
        cmd.Parameters.AddWithValue("$RemoteEngine", d.RemoteEngine ?? "UltraRemote");
        cmd.Parameters.AddWithValue("$AgentEngine", d.AgentEngine ?? "");
        cmd.Parameters.AddWithValue("$MonitorCount", d.MonitorCount);
        cmd.Parameters.AddWithValue("$UptimeSeconds", d.UptimeSeconds);
        cmd.Parameters.AddWithValue("$AppVersion", d.AppVersion ?? "");
        cmd.ExecuteNonQuery();
    }

    public List<DeviceRecord> GetAllDevices()
    {
        using var conn = GetConnection();
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT * FROM Devices ORDER BY LastSeen DESC;";
        using var reader = cmd.ExecuteReader();
        var list = new List<DeviceRecord>();
        while (reader.Read())
        {
            list.Add(new DeviceRecord
            {
                Hostname = reader.GetString(reader.GetOrdinal("Hostname")),
                Id = reader.IsDBNull(reader.GetOrdinal("Id")) ? "" : reader.GetString(reader.GetOrdinal("Id")),
                IpAddress = reader.IsDBNull(reader.GetOrdinal("IpAddress")) ? "" : reader.GetString(reader.GetOrdinal("IpAddress")),
                MacAddress = reader.IsDBNull(reader.GetOrdinal("MacAddress")) ? "" : reader.GetString(reader.GetOrdinal("MacAddress")),
                SerialNumber = reader.IsDBNull(reader.GetOrdinal("SerialNumber")) ? "" : reader.GetString(reader.GetOrdinal("SerialNumber")),
                BranchLocation = reader.IsDBNull(reader.GetOrdinal("BranchLocation")) ? "" : reader.GetString(reader.GetOrdinal("BranchLocation")),
                LoggedInUser = reader.IsDBNull(reader.GetOrdinal("LoggedInUser")) ? "" : reader.GetString(reader.GetOrdinal("LoggedInUser")),
                AnyDeskId = reader.IsDBNull(reader.GetOrdinal("AnyDeskId")) ? "" : reader.GetString(reader.GetOrdinal("AnyDeskId")),
                AnyDeskInstalled = reader.GetInt64(reader.GetOrdinal("AnyDeskInstalled")) == 1,
                RdpEnabled = reader.GetInt64(reader.GetOrdinal("RdpEnabled")) == 1,
                Status = reader.IsDBNull(reader.GetOrdinal("Status")) ? "Offline" : reader.GetString(reader.GetOrdinal("Status")),
                SupportRequestMessage = reader.IsDBNull(reader.GetOrdinal("SupportRequestMessage")) ? "" : reader.GetString(reader.GetOrdinal("SupportRequestMessage")),
                CpuLoadPercent = reader.GetDouble(reader.GetOrdinal("CpuLoadPercent")),
                RamUsagePercent = reader.GetDouble(reader.GetOrdinal("RamUsagePercent")),
                DiskFreePercent = reader.GetDouble(reader.GetOrdinal("DiskFreePercent")),
                OsVersion = reader.IsDBNull(reader.GetOrdinal("OsVersion")) ? "" : reader.GetString(reader.GetOrdinal("OsVersion")),
                OsBuild = reader.IsDBNull(reader.GetOrdinal("OsBuild")) ? "" : reader.GetString(reader.GetOrdinal("OsBuild")),
                MeshNodeId = reader.IsDBNull(reader.GetOrdinal("MeshNodeId")) ? "" : reader.GetString(reader.GetOrdinal("MeshNodeId")),
                MeshAgentRunning = reader.GetInt64(reader.GetOrdinal("MeshAgentRunning")) == 1,
                LastSeen = DateTime.Parse(reader.GetString(reader.GetOrdinal("LastSeen"))),
                RemoteId = GetSafeString(reader, "RemoteId"),
                RemotePassword = GetSafeString(reader, "RemotePassword", "SVLL@Remote2026"),
                RemoteEngine = GetSafeString(reader, "RemoteEngine", "UltraRemote"),
                AgentEngine = GetSafeString(reader, "AgentEngine"),
                MonitorCount = GetSafeInt(reader, "MonitorCount", 1),
                UptimeSeconds = GetSafeLong(reader, "UptimeSeconds", 0),
                AppVersion = GetSafeString(reader, "AppVersion"),
                IsLocked = GetSafeInt(reader, "IsLocked", 0) == 1,
                LockedBy = GetSafeString(reader, "LockedBy"),
                LockedAtUtc = GetSafeString(reader, "LockedAtUtc"),
                HasCustomLockPassword = !string.IsNullOrEmpty(GetSafeString(reader, "LockPasswordHash"))
            });
        }
        return list;
    }

    public DeviceRecord? GetDevice(string hostname)
    {
        return GetAllDevices().FirstOrDefault(d => string.Equals(d.Hostname, hostname.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    public void SetDeviceLock(string hostname, bool locked, string lockedBy, string? customDevicePassword)
    {
        using var conn = GetConnection();
        conn.Open();
        using var cmd = conn.CreateCommand();
        if (locked)
        {
            string hash = "";
            string salt = "";
            if (!string.IsNullOrWhiteSpace(customDevicePassword))
                (hash, salt) = PanelAuthService.HashSecret(customDevicePassword);

            cmd.CommandText = """
                UPDATE Devices SET
                    IsLocked = 1,
                    LockedBy = $LockedBy,
                    LockedAtUtc = $LockedAtUtc,
                    LockPasswordHash = $Hash,
                    LockPasswordSalt = $Salt
                WHERE lower(Hostname) = lower($Hostname);
                """;
            cmd.Parameters.AddWithValue("$Hostname", hostname.Trim());
            cmd.Parameters.AddWithValue("$LockedBy", lockedBy);
            cmd.Parameters.AddWithValue("$LockedAtUtc", DateTime.UtcNow.ToString("O"));
            cmd.Parameters.AddWithValue("$Hash", hash);
            cmd.Parameters.AddWithValue("$Salt", salt);
        }
        else
        {
            cmd.CommandText = """
                UPDATE Devices SET
                    IsLocked = 0,
                    LockedBy = '',
                    LockedAtUtc = '',
                    LockPasswordHash = '',
                    LockPasswordSalt = ''
                WHERE lower(Hostname) = lower($Hostname);
                """;
            cmd.Parameters.AddWithValue("$Hostname", hostname.Trim());
        }
        cmd.ExecuteNonQuery();
    }

    public bool VerifyDeviceLockPassword(string hostname, string candidatePassword)
    {
        using var conn = GetConnection();
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT LockPasswordHash, LockPasswordSalt FROM Devices WHERE lower(Hostname)=lower($h) LIMIT 1;";
        cmd.Parameters.AddWithValue("$h", hostname.Trim());
        using var r = cmd.ExecuteReader();
        if (!r.Read()) return false;
        string hash = GetSafeString(r, "LockPasswordHash");
        string salt = GetSafeString(r, "LockPasswordSalt");
        return !string.IsNullOrEmpty(hash) && !string.IsNullOrEmpty(salt) && PanelAuthService.VerifySecret(candidatePassword, hash, salt);
    }

    public void QueueAgentUninstall(string hostname, string targetUser, string branchLocation, string requestedBy, string notes)
    {
        using var conn = GetConnection();
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO PendingAgentUninstalls (Hostname, TargetUser, BranchLocation, RequestedBy, RequestedAtUtc, CommandDeliveredAtUtc, CompletedAtUtc, Status, Notes)
            VALUES ($Hostname, $TargetUser, $BranchLocation, $RequestedBy, $RequestedAtUtc, '', '', 'Pending', $Notes)
            ON CONFLICT(Hostname) DO UPDATE SET
                TargetUser = CASE WHEN $TargetUser != '' THEN $TargetUser ELSE TargetUser END,
                BranchLocation = CASE WHEN $BranchLocation != '' THEN $BranchLocation ELSE BranchLocation END,
                RequestedBy = $RequestedBy,
                RequestedAtUtc = $RequestedAtUtc,
                CommandDeliveredAtUtc = '',
                CompletedAtUtc = '',
                Status = 'Pending',
                Notes = $Notes;
            """;
        cmd.Parameters.AddWithValue("$Hostname", hostname.Trim());
        cmd.Parameters.AddWithValue("$TargetUser", targetUser);
        cmd.Parameters.AddWithValue("$BranchLocation", branchLocation);
        cmd.Parameters.AddWithValue("$RequestedBy", requestedBy);
        cmd.Parameters.AddWithValue("$RequestedAtUtc", DateTime.UtcNow.ToString("O"));
        cmd.Parameters.AddWithValue("$Notes", notes);
        cmd.ExecuteNonQuery();
    }

    public PendingUninstallRecord? GetPendingUninstall(string hostname)
    {
        using var conn = GetConnection();
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT * FROM PendingAgentUninstalls WHERE lower(Hostname)=lower($h) LIMIT 1;";
        cmd.Parameters.AddWithValue("$h", hostname.Trim());
        using var r = cmd.ExecuteReader();
        if (!r.Read()) return null;
        return new PendingUninstallRecord
        {
            Hostname = GetSafeString(r, "Hostname"),
            TargetUser = GetSafeString(r, "TargetUser"),
            BranchLocation = GetSafeString(r, "BranchLocation"),
            RequestedBy = GetSafeString(r, "RequestedBy"),
            RequestedAtUtc = GetSafeString(r, "RequestedAtUtc"),
            CommandDeliveredAtUtc = GetSafeString(r, "CommandDeliveredAtUtc"),
            CompletedAtUtc = GetSafeString(r, "CompletedAtUtc"),
            Status = GetSafeString(r, "Status"),
            Notes = GetSafeString(r, "Notes")
        };
    }

    public List<PendingUninstallRecord> ListPendingUninstalls()
    {
        using var conn = GetConnection();
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT * FROM PendingAgentUninstalls ORDER BY RequestedAtUtc DESC;";
        using var r = cmd.ExecuteReader();
        var list = new List<PendingUninstallRecord>();
        while (r.Read())
        {
            list.Add(new PendingUninstallRecord
            {
                Hostname = GetSafeString(r, "Hostname"),
                TargetUser = GetSafeString(r, "TargetUser"),
                BranchLocation = GetSafeString(r, "BranchLocation"),
                RequestedBy = GetSafeString(r, "RequestedBy"),
                RequestedAtUtc = GetSafeString(r, "RequestedAtUtc"),
                CommandDeliveredAtUtc = GetSafeString(r, "CommandDeliveredAtUtc"),
                CompletedAtUtc = GetSafeString(r, "CompletedAtUtc"),
                Status = GetSafeString(r, "Status"),
                Notes = GetSafeString(r, "Notes")
            });
        }
        return list;
    }

    public void MarkUninstallDelivered(string hostname)
    {
        using var conn = GetConnection();
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            UPDATE PendingAgentUninstalls
            SET CommandDeliveredAtUtc = CASE WHEN CommandDeliveredAtUtc = '' THEN $ts ELSE CommandDeliveredAtUtc END,
                Status = CASE WHEN Status = 'Completed' THEN 'Completed' ELSE 'CommandDelivered' END
            WHERE lower(Hostname) = lower($h);
            """;
        cmd.Parameters.AddWithValue("$h", hostname.Trim());
        cmd.Parameters.AddWithValue("$ts", DateTime.UtcNow.ToString("O"));
        cmd.ExecuteNonQuery();
    }

    public void MarkUninstallCompleted(string hostname, string? details)
    {
        using var conn = GetConnection();
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            UPDATE PendingAgentUninstalls
            SET CompletedAtUtc = $ts,
                Status = 'Completed',
                Notes = CASE WHEN $details != '' THEN $details ELSE Notes END
            WHERE lower(Hostname) = lower($h);
            """;
        cmd.Parameters.AddWithValue("$h", hostname.Trim());
        cmd.Parameters.AddWithValue("$ts", DateTime.UtcNow.ToString("O"));
        cmd.Parameters.AddWithValue("$details", details ?? "");
        cmd.ExecuteNonQuery();
    }

    public bool DeletePendingUninstall(string hostname)
    {
        using var conn = GetConnection();
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM PendingAgentUninstalls WHERE lower(Hostname)=lower($h);";
        cmd.Parameters.AddWithValue("$h", hostname.Trim());
        return cmd.ExecuteNonQuery() > 0;
    }

    private static int GetSafeInt(SqliteDataReader r, string col, int fallback = 0)
    {
        try
        {
            int ord = r.GetOrdinal(col);
            return r.IsDBNull(ord) ? fallback : r.GetInt32(ord);
        }
        catch { return fallback; }
    }

    private static long GetSafeLong(SqliteDataReader r, string col, long fallback = 0)
    {
        try
        {
            int ord = r.GetOrdinal(col);
            return r.IsDBNull(ord) ? fallback : r.GetInt64(ord);
        }
        catch { return fallback; }
    }

    private static string GetSafeString(SqliteDataReader r, string col, string defaultVal = "")
    {
        try
        {
            int ord = r.GetOrdinal(col);
            return r.IsDBNull(ord) ? defaultVal : r.GetString(ord);
        }
        catch { return defaultVal; }
    }

    public void DeleteDevice(string hostname)
    {
        using var conn = GetConnection();
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM Devices WHERE Hostname=$h;";
        cmd.Parameters.AddWithValue("$h", hostname);
        cmd.ExecuteNonQuery();
    }

    public bool UpdateDeviceDetails(string hostname, string? branch, string? user, string? password, string? notes)
    {
        using var conn = GetConnection();
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            UPDATE Devices SET
                BranchLocation = CASE WHEN $Branch != '' THEN $Branch ELSE BranchLocation END,
                LoggedInUser = CASE WHEN $User != '' THEN $User ELSE LoggedInUser END,
                RemotePassword = CASE WHEN $Password != '' THEN $Password ELSE RemotePassword END,
                SupportRequestMessage = CASE WHEN $Notes != '' THEN $Notes ELSE SupportRequestMessage END
            WHERE Hostname = $Hostname;
            """;
        cmd.Parameters.AddWithValue("$Hostname", hostname);
        cmd.Parameters.AddWithValue("$Branch", branch ?? "");
        cmd.Parameters.AddWithValue("$User", user ?? "");
        cmd.Parameters.AddWithValue("$Password", password ?? "");
        cmd.Parameters.AddWithValue("$Notes", notes ?? "");
        return cmd.ExecuteNonQuery() > 0;
    }

    public string InsertTicket(TicketRecord t)
    {
        string safeHost = string.IsNullOrWhiteSpace(t.Hostname) ? "HOST" : t.Hostname.Trim();
        string cloudId = "CLT-" + DateTime.UtcNow.ToString("yyMMdd-HHmmss-fff") + "-" + safeHost[..Math.Min(4, safeHost.Length)];
        using var conn = GetConnection();
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO Tickets (CloudTicketId,TicketId,Title,Description,Category,Priority,Status,
                CreatedAt,UpdatedAt,CreatedBy,UserContact,BranchLocation,Hostname,IpAddress,AnyDeskId,
                AttachedDiagnosticsJson,AiTriageTranscript,AdminNotes,AdminReply,AdminReplyAt,
                AssignedTechnician,FiledViaAi)
            VALUES ($CloudTicketId,$TicketId,$Title,$Description,$Category,$Priority,$Status,
                $CreatedAt,$UpdatedAt,$CreatedBy,$UserContact,$BranchLocation,$Hostname,$IpAddress,$AnyDeskId,
                $AttachedDiagnosticsJson,$AiTriageTranscript,$AdminNotes,$AdminReply,$AdminReplyAt,
                $AssignedTechnician,$FiledViaAi);
            """;
        cmd.Parameters.AddWithValue("$CloudTicketId", cloudId);
        cmd.Parameters.AddWithValue("$TicketId", t.TicketId ?? "");
        cmd.Parameters.AddWithValue("$Title", t.Title ?? "");
        cmd.Parameters.AddWithValue("$Description", t.Description ?? "");
        cmd.Parameters.AddWithValue("$Category", t.Category ?? "General");
        cmd.Parameters.AddWithValue("$Priority", t.Priority ?? "Medium");
        cmd.Parameters.AddWithValue("$Status", "Open");
        cmd.Parameters.AddWithValue("$CreatedAt", DateTime.UtcNow.ToString("O"));
        cmd.Parameters.AddWithValue("$UpdatedAt", DateTime.UtcNow.ToString("O"));
        cmd.Parameters.AddWithValue("$CreatedBy", t.CreatedBy ?? "");
        cmd.Parameters.AddWithValue("$UserContact", t.UserContact ?? "");
        cmd.Parameters.AddWithValue("$BranchLocation", t.BranchLocation ?? "");
        cmd.Parameters.AddWithValue("$Hostname", t.Hostname ?? "");
        cmd.Parameters.AddWithValue("$IpAddress", t.IpAddress ?? "");
        cmd.Parameters.AddWithValue("$AnyDeskId", t.AnyDeskId ?? "");
        cmd.Parameters.AddWithValue("$AttachedDiagnosticsJson", t.AttachedDiagnosticsJson ?? "");
        cmd.Parameters.AddWithValue("$AiTriageTranscript", t.AiTriageTranscript ?? "");
        cmd.Parameters.AddWithValue("$AdminNotes", "");
        cmd.Parameters.AddWithValue("$AdminReply", "");
        cmd.Parameters.AddWithValue("$AdminReplyAt", DBNull.Value);
        cmd.Parameters.AddWithValue("$AssignedTechnician", "Kunal Turkar (SVLL IT)");
        cmd.Parameters.AddWithValue("$FiledViaAi", t.FiledViaAi ? 1 : 0);
        cmd.ExecuteNonQuery();
        return cloudId;
    }

    public List<TicketRecord> GetAllTickets()
    {
        using var conn = GetConnection();
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT * FROM Tickets ORDER BY CreatedAt DESC;";
        return ReadTickets(cmd);
    }

    public TicketRecord? GetTicket(string cloudId)
    {
        using var conn = GetConnection();
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT * FROM Tickets WHERE CloudTicketId=$id;";
        cmd.Parameters.AddWithValue("$id", cloudId);
        var list = ReadTickets(cmd);
        return list.FirstOrDefault();
    }

    public bool UpdateTicket(string cloudId, TicketUpdateRequest update)
    {
        using var conn = GetConnection();
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            UPDATE Tickets SET
                Status=$Status, AdminNotes=$AdminNotes, AdminReply=$AdminReply,
                AdminReplyAt=$AdminReplyAt, UpdatedAt=$UpdatedAt,
                AssignedTechnician=$AssignedTechnician
            WHERE CloudTicketId=$id;
            """;
        cmd.Parameters.AddWithValue("$Status", update.Status ?? "Resolved");
        cmd.Parameters.AddWithValue("$AdminNotes", update.AdminNotes ?? "");
        cmd.Parameters.AddWithValue("$AdminReply", update.AdminReply ?? "");
        cmd.Parameters.AddWithValue("$AdminReplyAt", string.IsNullOrEmpty(update.AdminReply) ? DBNull.Value : DateTime.UtcNow.ToString("O"));
        cmd.Parameters.AddWithValue("$UpdatedAt", DateTime.UtcNow.ToString("O"));
        cmd.Parameters.AddWithValue("$AssignedTechnician", update.AssignedTechnician ?? "Kunal Turkar (SVLL IT)");
        cmd.Parameters.AddWithValue("$id", cloudId);
        return cmd.ExecuteNonQuery() > 0;
    }

    private static List<TicketRecord> ReadTickets(SqliteCommand cmd)
    {
        using var reader = cmd.ExecuteReader();
        var list = new List<TicketRecord>();
        while (reader.Read())
        {
            list.Add(new TicketRecord
            {
                CloudTicketId = reader.GetString(reader.GetOrdinal("CloudTicketId")),
                TicketId = reader.IsDBNull(reader.GetOrdinal("TicketId")) ? "" : reader.GetString(reader.GetOrdinal("TicketId")),
                Title = reader.IsDBNull(reader.GetOrdinal("Title")) ? "" : reader.GetString(reader.GetOrdinal("Title")),
                Description = reader.IsDBNull(reader.GetOrdinal("Description")) ? "" : reader.GetString(reader.GetOrdinal("Description")),
                Category = reader.IsDBNull(reader.GetOrdinal("Category")) ? "General" : reader.GetString(reader.GetOrdinal("Category")),
                Priority = reader.IsDBNull(reader.GetOrdinal("Priority")) ? "Medium" : reader.GetString(reader.GetOrdinal("Priority")),
                Status = reader.IsDBNull(reader.GetOrdinal("Status")) ? "Open" : reader.GetString(reader.GetOrdinal("Status")),
                CreatedAt = DateTime.Parse(reader.GetString(reader.GetOrdinal("CreatedAt"))),
                UpdatedAt = reader.IsDBNull(reader.GetOrdinal("UpdatedAt")) ? null : DateTime.Parse(reader.GetString(reader.GetOrdinal("UpdatedAt"))),
                CreatedBy = reader.IsDBNull(reader.GetOrdinal("CreatedBy")) ? "" : reader.GetString(reader.GetOrdinal("CreatedBy")),
                UserContact = reader.IsDBNull(reader.GetOrdinal("UserContact")) ? "" : reader.GetString(reader.GetOrdinal("UserContact")),
                BranchLocation = reader.IsDBNull(reader.GetOrdinal("BranchLocation")) ? "" : reader.GetString(reader.GetOrdinal("BranchLocation")),
                Hostname = reader.IsDBNull(reader.GetOrdinal("Hostname")) ? "" : reader.GetString(reader.GetOrdinal("Hostname")),
                IpAddress = reader.IsDBNull(reader.GetOrdinal("IpAddress")) ? "" : reader.GetString(reader.GetOrdinal("IpAddress")),
                AnyDeskId = reader.IsDBNull(reader.GetOrdinal("AnyDeskId")) ? "" : reader.GetString(reader.GetOrdinal("AnyDeskId")),
                AttachedDiagnosticsJson = reader.IsDBNull(reader.GetOrdinal("AttachedDiagnosticsJson")) ? "" : reader.GetString(reader.GetOrdinal("AttachedDiagnosticsJson")),
                AiTriageTranscript = reader.IsDBNull(reader.GetOrdinal("AiTriageTranscript")) ? "" : reader.GetString(reader.GetOrdinal("AiTriageTranscript")),
                AdminNotes = reader.IsDBNull(reader.GetOrdinal("AdminNotes")) ? "" : reader.GetString(reader.GetOrdinal("AdminNotes")),
                AdminReply = reader.IsDBNull(reader.GetOrdinal("AdminReply")) ? "" : reader.GetString(reader.GetOrdinal("AdminReply")),
                AdminReplyAt = reader.IsDBNull(reader.GetOrdinal("AdminReplyAt")) ? null : DateTime.Parse(reader.GetString(reader.GetOrdinal("AdminReplyAt"))),
                AssignedTechnician = reader.IsDBNull(reader.GetOrdinal("AssignedTechnician")) ? "" : reader.GetString(reader.GetOrdinal("AssignedTechnician")),
                FiledViaAi = reader.GetInt64(reader.GetOrdinal("FiledViaAi")) == 1,
            });
        }
        return list;
    }

    private SqliteConnection GetConnection() => new(_connectionString);
}

// =============================================================================
// DATA TRANSFER OBJECTS (matches SVLL client models)
// =============================================================================

public class DeviceRecord
{
    public string Hostname { get; set; } = "";
    public string Id { get; set; } = "";
    public string IpAddress { get; set; } = "";
    public string MacAddress { get; set; } = "";
    public string SerialNumber { get; set; } = "";
    public string BranchLocation { get; set; } = "";
    public string LoggedInUser { get; set; } = "";
    public string AnyDeskId { get; set; } = "";
    public bool AnyDeskInstalled { get; set; }
    public bool RdpEnabled { get; set; }
    public string Status { get; set; } = "Online";
    public string SupportRequestMessage { get; set; } = "";
    public double CpuLoadPercent { get; set; }
    public double RamUsagePercent { get; set; }
    public double DiskFreePercent { get; set; }
    public string OsVersion { get; set; } = "";
    public string OsBuild { get; set; } = "";
    public string MeshNodeId { get; set; } = "";
    public bool MeshAgentRunning { get; set; }
    public DateTime LastSeen { get; set; } = DateTime.UtcNow;
    public string RemoteId { get; set; } = "";
    public string RemotePassword { get; set; } = "SVLL@Remote2026";
    public string RemoteEngine { get; set; } = "UltraRemote";
    public string AgentEngine { get; set; } = "";
    public int MonitorCount { get; set; } = 1;
    public long UptimeSeconds { get; set; } = 0;
    public string AppVersion { get; set; } = "";
    public bool IsLocked { get; set; }
    public string LockedBy { get; set; } = "";
    public string LockedAtUtc { get; set; } = "";
    public bool HasCustomLockPassword { get; set; }
}

public class TicketRecord
{
    public string CloudTicketId { get; set; } = "";
    public string TicketId { get; set; } = "";
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public string Category { get; set; } = "General";
    public string Priority { get; set; } = "Medium";
    public string Status { get; set; } = "Open";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
    public string CreatedBy { get; set; } = "";
    public string UserContact { get; set; } = "";
    public string BranchLocation { get; set; } = "";
    public string Hostname { get; set; } = "";
    public string IpAddress { get; set; } = "";
    public string AnyDeskId { get; set; } = "";
    public string AttachedDiagnosticsJson { get; set; } = "";
    public string AiTriageTranscript { get; set; } = "";
    public string AdminNotes { get; set; } = "";
    public string AdminReply { get; set; } = "";
    public DateTime? AdminReplyAt { get; set; }
    public string AssignedTechnician { get; set; } = "";
    public bool FiledViaAi { get; set; }
}

public class TicketUpdateRequest
{
    public string? Status { get; set; }
    public string? AdminNotes { get; set; }
    public string? AdminReply { get; set; }
    public string? AssignedTechnician { get; set; }
}

public class PanelReplyRequest
{
    public string CloudTicketId { get; set; } = "";
    public string AdminReply { get; set; } = "";
    public string Status { get; set; } = "Resolved";
}

public class DeviceEditRequest
{
    public string Hostname { get; set; } = "";
    public string? BranchLocation { get; set; }
    public string? LoggedInUser { get; set; }
    public string? RemotePassword { get; set; }
    public string? Notes { get; set; }
}

public class DeviceDeleteRequest
{
    public string Hostname { get; set; } = "";
}

public class ServerSettingsUpdateRequest
{
    public int? IdleTimeoutMinutes { get; set; }
    public int? MaxFailedAttempts { get; set; }
    public int? LockoutSeconds { get; set; }
    public string? NewPassword { get; set; }
    public string? MasterUsername { get; set; }
    public PanelCustomizationSettings? Customization { get; set; }
}

public class DeviceLockRequest
{
    public string Hostname { get; set; } = "";
    public bool Locked { get; set; }
    public string? DevicePassword { get; set; }
    public string? Password { get; set; }
}

public class DeviceAccessVerifyRequest
{
    public string Hostname { get; set; } = "";
    public string Password { get; set; } = "";
}

public class PanelUserUpsertRequest
{
    public string? Username { get; set; }
    public string? DisplayName { get; set; }
    public string? Role { get; set; }
    public string? Password { get; set; }
    public bool CanRemoteControl { get; set; } = true;
    public bool CanEditDevices { get; set; } = false;
    public bool CanManageTickets { get; set; } = true;
    public string? AllowedBranches { get; set; } = "*";
    public bool Enabled { get; set; } = true;
}

public class AgentSelfUninstallRequest
{
    public string Hostname { get; set; } = "";
    public string? TargetUser { get; set; }
    public string AdminPassword { get; set; } = "";
    public string? Reason { get; set; }
}

public class AgentAllowReenrollRequest
{
    public string Hostname { get; set; } = "";
    public string? AdminPassword { get; set; }
}

public class AgentUninstallAckRequest
{
    public string Hostname { get; set; } = "";
    public string? Details { get; set; }
}

public class PendingUninstallRecord
{
    public string Hostname { get; set; } = "";
    public string TargetUser { get; set; } = "";
    public string BranchLocation { get; set; } = "";
    public string RequestedBy { get; set; } = "";
    public string RequestedAtUtc { get; set; } = "";
    public string CommandDeliveredAtUtc { get; set; } = "";
    public string CompletedAtUtc { get; set; } = "";
    public string Status { get; set; } = "";
    public string Notes { get; set; } = "";
}

