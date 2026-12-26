using System.Security.Cryptography;
using System.Text;
using Jellyfin.Data.Enums;
using MediaBrowser.Controller.Dto;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Dto;
using MediaBrowser.Model.Querying;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using System.Text.RegularExpressions;
using MediaBrowser.Model.Entities;

namespace Jellyfin.Plugin.LibraryPin;

public class PlaceholderFilter : IAsyncActionFilter
{
    private readonly IUserManager users;
    private readonly ILibraryManager libraries;
    private readonly IDtoService dto;
    public PlaceholderFilter(IUserManager users, ILibraryManager libraries, IDtoService dto)
    { this.users = users; this.libraries = libraries; this.dto = dto; }

    private static Guid PlaceholderId(Guid root) =>
        new(SHA256.HashData(Encoding.UTF8.GetBytes("LibraryPin:placeholder:" + root)).AsSpan(0, 16));

    private static BaseItemDto Placeholder(Guid root) => new() {
        Id = PlaceholderId(root), ParentId = root,
        Name = "Biblioteca bloqueada", SortName = "Biblioteca bloqueada",
        Type = BaseItemKind.Folder, IsFolder = true, ChildCount = 0,
        ImageTags = new Dictionary<ImageType, string> { [ImageType.Primary] = "librarypin213" },
        Overview = "Introduz o PIN no painel de administração para desbloquear."
    };

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var config = Plugin.Instance?.Configuration;
        var imageMatch = Regex.Match(context.HttpContext.Request.Path.Value ?? "", @"/Items/([a-fA-F0-9-]{32,36})/Images/Primary(?:/|$)", RegexOptions.IgnoreCase);
        if (config?.Locked == true && imageMatch.Success && Guid.TryParse(imageMatch.Groups[1].Value, out var imageId)
            && config.LibraryIds.Any(x => Guid.TryParse(x, out var root) && PlaceholderId(root) == imageId)) {
            using var stream = typeof(Plugin).Assembly.GetManifestResourceStream("Jellyfin.Plugin.LibraryPin.locked.png");
            if (stream is not null) {
                using var buffer = new MemoryStream();
                stream.CopyTo(buffer);
                context.Result = new FileContentResult(buffer.ToArray(), "image/png");
                return;
            }
        }
        var isTv = ClientPresentation.IsAndroidTv(context.HttpContext);
        var controller = context.Controller.GetType().FullName;
        var action = context.ActionDescriptor.RouteValues["action"];
        bool list = controller == "Jellyfin.Api.Controllers.ItemsController" && action is "GetItems" or "GetItemsLegacy";
        bool detail = controller == "Jellyfin.Api.Controllers.UserLibraryController" && action is "GetItem" or "GetItemLegacy";
        if (!list && !detail) { await next(); return; }
        var c = Plugin.Instance?.Configuration;
        var user = users.GetUserByName(context.HttpContext.User.Identity?.Name ?? "");
        if (c?.Locked != true || user is null) { await next(); return; }
        if (context.ActionArguments.TryGetValue("userId", out var uid) && uid is Guid requested && requested != user.Id)
        { await next(); return; }
        var snapshot = c.Snapshots.FirstOrDefault(x => x.UserId == user.Id);
        if (snapshot is null) { await next(); return; }
        foreach (var raw in c.LibraryIds) {
            if (!Guid.TryParse(raw, out var root) || (!snapshot.AllFolders && !snapshot.Folders.Contains(root))) continue;
            if (list && !context.HttpContext.Request.Query.ContainsKey("searchTerm") &&
                context.ActionArguments.TryGetValue("parentId", out var parent) && parent is Guid p && p == root) {
                context.Result = new ObjectResult(new QueryResult<BaseItemDto>(isTv ? new[] { Placeholder(root) } : Array.Empty<BaseItemDto>()));
                return;
            }
            if (detail && context.ActionArguments.TryGetValue("itemId", out var id) && id is Guid itemId) {
                if (itemId == PlaceholderId(root)) {
                    context.Result = isTv ? new ObjectResult(Placeholder(root)) : new NotFoundResult(); return;
                }
                if (itemId == root) {
                    var item = libraries.GetItemById(root);
                    if (item is null) continue;
                    var view = dto.GetBaseItemDto(item, new DtoOptions(), user, null);
                    view.ChildCount = isTv ? 1 : 0;
                    view.RecursiveItemCount = isTv ? 1 : 0;
                    context.Result = new ObjectResult(view); return;
                }
            }
        }
        await next();
    }
}



