using MediaBrowser.Controller.Plugins;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Library;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.LibraryPin;

public class Registrator : IPluginServiceRegistrator
{
    public void RegisterServices(IServiceCollection services, IServerApplicationHost host)
    {
        services.AddHostedService<Reconciler>();
        services.AddScoped<LockedViewsFilter>();
        services.AddScoped<PlaceholderFilter>();
        services.Configure<MvcOptions>(options => { options.Filters.AddService<LockedViewsFilter>(); options.Filters.AddService<PlaceholderFilter>(); });
    }
}
public class Reconciler : BackgroundService
{
    private readonly IUserManager users;
    private readonly ILibraryManager libraries;
    private readonly ILogger<Reconciler> log;
    public Reconciler(IUserManager users, ILibraryManager libraries, ILogger<Reconciler> log)
    { this.users = users; this.libraries = libraries; this.log = log; }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Reconcile once at startup if a lock was already active.
        await PinController.Sync.WaitAsync(stoppingToken);
        try {
            var p = Plugin.Instance;
            if (p?.Configuration.Locked != true) return;
            var c = p.Configuration;
            bool changed = false;
            bool compatible = true;
            foreach (var u in users.GetUsers()) {
                var policy = users.GetUserDto(u).Policy;
                if (policy.BlockedMediaFolders?.Length > 0) {
                    compatible = false;
                    log.LogError("Library PIN: conta {UserId} tem restrições BlockedMediaFolders incompatíveis", u.Id);
                    continue;
                }
                if (c.Snapshots.Any(s => s.UserId == u.Id)) continue;
                c.Snapshots.Add(new UserAccessSnapshot { UserId = u.Id, AllFolders = policy.EnableAllFolders, Folders = policy.EnabledFolders });
                changed = true;
            }
            if (changed) p.SaveConfiguration();
            await new PinController(users, libraries).ApplyLocked(c);
            PinController.Applied = compatible;
        } catch (Exception ex) {
            PinController.Applied = false;
            log.LogError(ex, "Library PIN: falha ao reconciliar permissões no arranque");
        } finally { PinController.Sync.Release(); }
    }
}



