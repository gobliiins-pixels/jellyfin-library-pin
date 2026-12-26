using MediaBrowser.Controller.Dto;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Dto;
using MediaBrowser.Model.Querying;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.LibraryPin;

public class LockedViewsFilter : IAsyncActionFilter
{
    private readonly IUserManager users;
    private readonly ILibraryManager libraries;
    private readonly IDtoService dto;
    private readonly ILogger<LockedViewsFilter> log;
    public LockedViewsFilter(IUserManager users, ILibraryManager libraries, IDtoService dto, ILogger<LockedViewsFilter> log)
    { this.users = users; this.libraries = libraries; this.dto = dto; this.log = log; }

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (context.Controller.GetType().FullName != "Jellyfin.Api.Controllers.UserViewsController"
            || context.ActionDescriptor.RouteValues["action"] is not ("GetUserViews" or "GetUserViewsLegacy")) {
            await next();
            return;
        }

        var executed = await next();
        try {
        var config = Plugin.Instance?.Configuration;
        if (config?.Locked != true || executed.Exception is not null ||
            executed.Result is not ObjectResult result || result.Value is not QueryResult<BaseItemDto> views) return;

        // The controller has already authorized the requested user.
        Guid? userId = context.ActionArguments.TryGetValue("userId", out var arg) && arg is Guid id ? id : null;
        var user = userId.HasValue ? users.GetUserById(userId.Value)
            : users.GetUserByName(context.HttpContext.User.Identity?.Name ?? "");
        if (user is null) return;
        var snapshot = config.Snapshots.FirstOrDefault(s => s.UserId == user.Id);
        if (snapshot is null) return;

        var existing = views.Items.ToList();
        var seen = existing.Select(x => x.Id).ToHashSet();
        var roots = new List<BaseItem>();
        foreach (var raw in config.LibraryIds) {
            if (!Guid.TryParse(raw, out var rootId) || seen.Contains(rootId) ||
                (!snapshot.AllFolders && !snapshot.Folders.Contains(rootId))) continue;
            var root = libraries.GetItemById(rootId);
            if (root is not null) roots.Add(root);
        }
        if (roots.Count == 0) return;
        var options = new DtoOptions();
        options.Fields = [.. options.Fields, ItemFields.PrimaryImageAspectRatio, ItemFields.DisplayPreferencesId];
        var placeholders = dto.GetBaseItemDtos(roots, options, user, null, true);
        foreach (var item in placeholders) {
            item.ChildCount = 0;
            item.RecursiveItemCount = 0;
            existing.Add(item);
        }
        result.Value = new QueryResult<BaseItemDto>(existing);
        } catch (Exception ex) { log.LogError(ex, "Library PIN: não foi possível apresentar a entrada bloqueada"); }
    }
}


