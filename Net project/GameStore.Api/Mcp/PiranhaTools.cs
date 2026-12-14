using System.ComponentModel;
using System.Text.Json;

using ModelContextProtocol.Server;

using Piranha;
using Piranha.Extend;
using Piranha.Extend.Blocks;
using Piranha.Extend.Fields;

using GameStore.Api.Models;


namespace GameStore.Api.Mcp;

using System.Reflection;
using Piranha;
using Piranha.Models;



public sealed class ColumnChildInput
{
    [Description(
        "Child block type: text, html/content, quote, separator, image, audio, video, page, or post."
    )]
    public string Type { get; set; } = string.Empty;

    [Description(
        "Text/HTML/quote content. Required for text/html/quote; otherwise null."
    )]
    public string? Content { get; set; }

    [Description(
        "Quote author. Only used for quote blocks; otherwise null."
    )]
    public string? Author { get; set; }

    [Description(
        "Media/Page/Post GUID as a string. For image, this is optional: use null to create an empty ImageBlock. Required for audio/video/page/post when those types need an existing resource."
    )]
    public string? ResourceId { get; set; }
}


[McpServerToolType]
public class PiranhaTools
{
    // =========================================================
    // LIST MEDIA
    // =========================================================

    [McpServerTool(
        Name = "list_media",
        ReadOnly = true,
        Destructive = false
    )]
    [Description(
        "Lists existing Piranha media items so the AI can inspect available files and obtain their media IDs before adding them to a page."
    )]
    public static async Task<string> ListMedia(
        IApi api)
    {
        var mediaItems =
            (await api.Media.GetAllByFolderIdAsync(null))
                .ToList();

        var folders =
            await api.Media.GetAllFoldersAsync();

        foreach (var folder in folders)
        {
            var folderItems =
                await api.Media.GetAllByFolderIdAsync(
                    folder.Id
                );

            mediaItems.AddRange(folderItems);
        }

        var items =
            mediaItems
                .OrderBy(media => media.Filename)
                .Take(100)
                .Select(media => new
                {
                    id = media.Id,
                    mediaId = media.Id,
                    filename = media.Filename,
                    title = media.Title,
                    altText = media.AltText,
                    description = media.Description,
                    contentType = media.ContentType,
                    type = media.Type.ToString(),
                    url = media.PublicUrl?
                        .Replace("~/", "/")
                })
                .ToList();

        return JsonSerializer.Serialize(
            new
            {
                success = true,
                count = items.Count,
                items
            }
        );
    }


    // =========================================================
    // SEARCH MEDIA
    // =========================================================

    [McpServerTool(
        Name = "search_media",
        ReadOnly = true,
        Destructive = false
    )]
    [Description(
        "Fuzzy-searches existing Piranha media by filename, title, alt text, or description. Use this only when the user explicitly asks to find or use an existing media item, or explicitly provides a filename/partial filename. Do not use this merely because the user asks to add an ImageBlock."
    )]
    public static async Task<string> SearchMedia(
        [Description(
            "Filename or partial search text, for example 'dog', 'ScreenSho', or 'IMG_5472'."
        )]
        string query,

        IApi api)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return JsonSerializer.Serialize(
                new
                {
                    success = false,
                    message = "Search query cannot be empty."
                }
            );
        }

        var normalizedQuery =
            query.Trim();

        var mediaItems =
            (await api.Media.GetAllByFolderIdAsync(null))
                .ToList();

        var folders =
            await api.Media.GetAllFoldersAsync();

        foreach (var folder in folders)
        {
            var folderItems =
                await api.Media.GetAllByFolderIdAsync(
                    folder.Id
                );

            mediaItems.AddRange(folderItems);
        }

        var matches =
            mediaItems
                .Select(media =>
                {
                    var filename =
                        media.Filename ?? string.Empty;

                    var title =
                        media.Title ?? string.Empty;

                    var altText =
                        media.AltText ?? string.Empty;

                    var description =
                        media.Description ?? string.Empty;

                    var score = 0;

                    if (string.Equals(
                            filename,
                            normalizedQuery,
                            StringComparison.OrdinalIgnoreCase))
                    {
                        score += 100;
                    }
                    else if (filename.StartsWith(
                                normalizedQuery,
                                StringComparison.OrdinalIgnoreCase))
                    {
                        score += 80;
                    }
                    else if (filename.Contains(
                                normalizedQuery,
                                StringComparison.OrdinalIgnoreCase))
                    {
                        score += 60;
                    }

                    if (title.Contains(
                            normalizedQuery,
                            StringComparison.OrdinalIgnoreCase))
                    {
                        score += 30;
                    }

                    if (altText.Contains(
                            normalizedQuery,
                            StringComparison.OrdinalIgnoreCase))
                    {
                        score += 20;
                    }

                    if (description.Contains(
                            normalizedQuery,
                            StringComparison.OrdinalIgnoreCase))
                    {
                        score += 10;
                    }

                    return new
                    {
                        media,
                        score
                    };
                })
                .Where(x => x.score > 0)
                .OrderByDescending(x => x.score)
                .ThenBy(x => x.media.Filename)
                .Take(20)
                .Select(x => new
                {
                    id = x.media.Id,
                    mediaId = x.media.Id,
                    filename = x.media.Filename,
                    title = x.media.Title,
                    altText = x.media.AltText,
                    description = x.media.Description,
                    contentType = x.media.ContentType,
                    type = x.media.Type.ToString(),
                    url = x.media.PublicUrl?
                        .Replace("~/", "/"),
                    score = x.score
                })
                .ToList();

        return JsonSerializer.Serialize(
            new
            {
                success = true,
                query = normalizedQuery,
                count = matches.Count,
                matches
            }
        );
    }

    // =========================================================
    // CREATE PAGE
    // =========================================================
//     [McpServerTool(
//     Name = "create_page",
//     ReadOnly = false,
//     Destructive = false
// )]
// [Description(
//     "Creates and publishes a new Piranha SimplePage. " +
//     "If a page with the same slug already exists, returns the existing page instead of creating a duplicate."
// )]
// public static async Task<string> CreatePage(
//     [Description("Page title, for example Service Page.")]
//     string title,

//     [Description("Page slug, for example service-page.")]
//     string slug,

//     IApi api)
// {
//     try
//     {
//         if (string.IsNullOrWhiteSpace(title))
//         {
//             return JsonSerializer.Serialize(new
//             {
//                 success = false,
//                 message = "Page title cannot be empty."
//             });
//         }

//         if (string.IsNullOrWhiteSpace(slug))
//         {
//             return JsonSerializer.Serialize(new
//             {
//                 success = false,
//                 message = "Page slug cannot be empty."
//             });
//         }

//         title = title.Trim();

//         slug = slug
//             .Trim()
//             .Trim('/')
//             .ToLowerInvariant()
//             .Replace(" ", "-");

//         var existing =
//             await api.Pages.GetBySlugAsync<SimplePage>(slug);

//         if (existing is not null)
//         {
//             return JsonSerializer.Serialize(new
//             {
//                 success = true,
//                 alreadyExists = true,
//                 id = existing.Id,
//                 siteId = existing.SiteId,
//                 title = existing.Title,
//                 slug = existing.Slug,
//                 url = "/" + existing.Slug.TrimStart('/')
//             });
//         }

//         var site =
//             await api.Sites.GetDefaultAsync();

//         if (site is null)
//         {
//             return JsonSerializer.Serialize(new
//             {
//                 success = false,
//                 message = "No default Piranha site was found."
//             });
//         }

//         var page =
//             await SimplePage.CreateAsync(api);

//         page.Id =
//             Guid.NewGuid();

//         page.SiteId =
//             site.Id;

//         page.Title =
//             title;

//         page.NavigationTitle =
//             title;

//         page.Slug =
//             slug;

//         page.Published =
//             DateTime.Now;

//         await api.Pages.SaveAsync(page);

//         return JsonSerializer.Serialize(new
//         {
//             success = true,
//             alreadyExists = false,
//             published = true,
//             message = "Page created and published successfully.",
//             id = page.Id,
//             siteId = page.SiteId,
//             title = page.Title,
//             slug = page.Slug,
//             url = "/" + page.Slug.TrimStart('/')
//         });
//     }
//     catch (Exception ex)
//     {
//         return JsonSerializer.Serialize(new
//         {
//             success = false,
//             error = ex.Message,
//             exceptionType = ex.GetType().FullName,
//             innerError = ex.InnerException?.Message
//         });
//     }
// }

// =========================================================
// LIST PAGE TYPES
// =========================================================

[McpServerTool(
    Name = "list_page_types",
    ReadOnly = true,
    Destructive = false
)]
[Description(
    "Lists all Piranha Page Types available in the current application. " +
    "Use this when you need to know which page types can be created."
)]
public static string ListPageTypes()
{
    try
    {
        var pageTypes =
            GetAvailablePageTypes()
                .Select(x => new
                {
                    pageType = x.DisplayName,
                    className = x.Type.Name
                })
                .OrderBy(x => x.pageType)
                .ToList();

        return JsonSerializer.Serialize(new
        {
            success = true,
            pageTypes = pageTypes
        });
    }
    catch (Exception ex)
    {
        return JsonSerializer.Serialize(new
        {
            success = false,
            error = ex.Message,
            exceptionType = ex.GetType().FullName
        });
    }
}


// =========================================================
// CREATE PAGE
// =========================================================

[McpServerTool(
    Name = "create_page",
    ReadOnly = false,
    Destructive = false
)]
[Description(
    "Creates and publishes a Piranha page using an existing Page Type. " +
    "The user must specify a valid page type. " +
    "If the requested page type does not exist, no page will be created. " +
    "Do not guess or automatically choose a page type."
)]
public static async Task<string> CreatePage(
    [Description(
        "Title of the new page, for example Customer Support."
    )]
    string title,

    [Description(
        "Slug of the new page, for example customer-support."
    )]
    string slug,

    [Description(
        "Existing Piranha Page Type display name, for example Simple Page or Contact Page. " +
        "Do not guess this value."
    )]
    string pageType,

    IApi api)
{
    try
    {
        // =================================================
        // 1. Validate
        // =================================================

        if (string.IsNullOrWhiteSpace(title))
        {
            return JsonSerializer.Serialize(new
            {
                success = false,
                message = "Page title cannot be empty."
            });
        }

        if (string.IsNullOrWhiteSpace(slug))
        {
            return JsonSerializer.Serialize(new
            {
                success = false,
                message = "Page slug cannot be empty."
            });
        }

        if (string.IsNullOrWhiteSpace(pageType))
        {
            return JsonSerializer.Serialize(new
            {
                success = false,
                message =
                    "Page type was not specified. " +
                    "The page was not created."
            });
        }


        title =
            title.Trim();

        slug =
            slug
                .Trim()
                .Trim('/')
                .ToLowerInvariant()
                .Replace(" ", "-");

        pageType =
            pageType.Trim();


        // =================================================
        // 2. Find requested Page Type
        // =================================================

        var availableTypes =
            GetAvailablePageTypes();


        var matchedType =
            availableTypes
                .FirstOrDefault(x =>
                    string.Equals(
                        x.DisplayName,
                        pageType,
                        StringComparison.OrdinalIgnoreCase
                    )
                    ||
                    string.Equals(
                        x.Type.Name,
                        pageType,
                        StringComparison.OrdinalIgnoreCase
                    )
                );


        if (matchedType is null)
        {
            return JsonSerializer.Serialize(new
            {
                success = false,

                message =
                    $"Page type '{pageType}' does not exist. " +
                    "The page was not created.",

                availablePageTypes =
                    availableTypes
                        .Select(x => x.DisplayName)
                        .OrderBy(x => x)
                        .ToList()
            });
        }


        // =================================================
        // 3. Get default site
        // =================================================

        var site =
            await api.Sites.GetDefaultAsync();


        if (site is null)
        {
            return JsonSerializer.Serialize(new
            {
                success = false,
                message =
                    "No default Piranha site was found."
            });
        }


        // =================================================
        // 4. Find Page<T> in inheritance chain
        //
        // Example:
        //
        // SimplePage
        //     ↓
        // Page<SimplePage>
        //
        // ContactPage
        //     ↓
        // Page<ContactPage>
        // =================================================

        Type? currentType =
            matchedType.Type;

        Type? genericPageType =
            null;


        while (
            currentType is not null
            &&
            currentType != typeof(object)
        )
        {
            if (
                currentType.IsGenericType
                &&
                currentType.GetGenericTypeDefinition()
                    == typeof(Page<>)
            )
            {
                genericPageType =
                    currentType;

                break;
            }

            currentType =
                currentType.BaseType;
        }


        if (genericPageType is null)
        {
            return JsonSerializer.Serialize(new
            {
                success = false,

                message =
                    $"Page type '{matchedType.DisplayName}' " +
                    "does not inherit from Piranha Page<T>."
            });
        }


        // =================================================
        // 5. Find CreateAsync
        // =================================================

        var createMethods =
            genericPageType
                .GetMethods(
                    BindingFlags.Public |
                    BindingFlags.Static |
                    BindingFlags.FlattenHierarchy
                )
                .Where(x =>
                    x.Name == "CreateAsync"
                )
                .ToList();


        MethodInfo? createMethod =
            null;


        foreach (
            var method in createMethods
        )
        {
            var parameters =
                method.GetParameters();


            if (
                parameters.Length >= 1
                &&
                typeof(IApi)
                    .IsAssignableFrom(
                        parameters[0].ParameterType
                    )
            )
            {
                createMethod =
                    method;

                break;
            }
        }


        if (createMethod is null)
        {
            return JsonSerializer.Serialize(new
            {
                success = false,

                message =
                    $"Could not find CreateAsync for " +
                    $"page type '{matchedType.DisplayName}'."
            });
        }


        // =================================================
        // 6. Build CreateAsync arguments
        //
        // First argument = IApi
        // Optional parameters get their default value
        // =================================================

        var createParameters =
            createMethod.GetParameters();


        var createArguments =
            new object?[createParameters.Length];


        createArguments[0] =
            api;


        for (
            var i = 1;
            i < createParameters.Length;
            i++
        )
        {
            if (
                createParameters[i].HasDefaultValue
            )
            {
                createArguments[i] =
                    createParameters[i]
                        .DefaultValue;
            }
            else
            {
                createArguments[i] =
                    null;
            }
        }


        // =================================================
        // 7. Dynamically call:
        //
        // SimplePage.CreateAsync(api)
        //
        // or:
        //
        // ContactPage.CreateAsync(api)
        // =================================================

        var taskObject =
            createMethod.Invoke(
                null,
                createArguments
            );


        if (taskObject is not Task createTask)
        {
            return JsonSerializer.Serialize(new
            {
                success = false,
                message =
                    "CreateAsync did not return a Task."
            });
        }


        await createTask;


        // =================================================
        // 8. Get Task<T>.Result
        // =================================================

        var resultProperty =
            createTask
                .GetType()
                .GetProperty("Result");


        if (resultProperty is null)
        {
            return JsonSerializer.Serialize(new
            {
                success = false,
                message =
                    "Could not read the page returned by CreateAsync."
            });
        }


        var pageObject =
            resultProperty
                .GetValue(
                    createTask
                );


        if (pageObject is not PageBase page)
        {
            return JsonSerializer.Serialize(new
            {
                success = false,
                message =
                    "CreateAsync did not return a Piranha Page."
            });
        }


        // =================================================
        // 9. Set common page properties
        // =================================================

        page.Id =
            Guid.NewGuid();

        page.SiteId =
            site.Id;

        page.Title =
            title;

        page.NavigationTitle =
            title;

        page.Slug =
            slug;

        page.Published =
            DateTime.Now;


        // =================================================
        // 10. Save using actual runtime Page Type
        // =================================================

        await SaveDynamicPage(
            api,
            matchedType.Type,
            page
        );


        // =================================================
        // 11. Return result
        // =================================================

        return JsonSerializer.Serialize(new
        {
            success = true,

            message =
                "Page created and published successfully.",

            published = true,

            pageType =
                matchedType.DisplayName,

            className =
                matchedType.Type.Name,

            id =
                page.Id,

            siteId =
                page.SiteId,

            title =
                page.Title,

            slug =
                page.Slug,

            url =
                "/" +
                page.Slug.TrimStart('/')
        });
    }
    catch (TargetInvocationException ex)
    {
        var realException =
            ex.InnerException
            ?? ex;

        return JsonSerializer.Serialize(new
        {
            success = false,

            error =
                realException.Message,

            exceptionType =
                realException
                    .GetType()
                    .FullName,

            innerError =
                realException
                    .InnerException?
                    .Message
        });
    }
    catch (Exception ex)
    {
        return JsonSerializer.Serialize(new
        {
            success = false,

            error =
                ex.Message,

            exceptionType =
                ex.GetType()
                    .FullName,

            innerError =
                ex.InnerException?
                    .Message
        });
    }
}


// =========================================================
// HELPER:
// GET ALL AVAILABLE PAGE TYPES
// =========================================================

private static List<PageTypeInfo>
    GetAvailablePageTypes()
{
    var result =
        new List<PageTypeInfo>();


    var types =
        typeof(Program)
            .Assembly
            .GetTypes();


    foreach (
        var type in types
    )
    {
        // Must be a Piranha page
        if (
            !typeof(PageBase)
                .IsAssignableFrom(type)
        )
        {
            continue;
        }


        // Ignore abstract types
        if (type.IsAbstract)
        {
            continue;
        }


        // Find [PageType(...)]
        var pageTypeAttribute =
            type
                .GetCustomAttributes(
                    inherit: true
                )
                .FirstOrDefault(
                    attribute =>
                        attribute
                            .GetType()
                            .Name
                        ==
                        "PageTypeAttribute"
                );


        if (
            pageTypeAttribute is null
        )
        {
            continue;
        }


        // Read Title from attribute
        var titleProperty =
            pageTypeAttribute
                .GetType()
                .GetProperty(
                    "Title"
                );


        var displayName =
            titleProperty?
                .GetValue(
                    pageTypeAttribute
                )?
                .ToString();


        if (
            string.IsNullOrWhiteSpace(
                displayName
            )
        )
        {
            displayName =
                type.Name;
        }


        result.Add(
            new PageTypeInfo
            {
                Type =
                    type,

                DisplayName =
                    displayName
            }
        );
    }


    return result;
}


// =========================================================
// HELPER:
// SAVE PAGE USING ACTUAL RUNTIME TYPE
// =========================================================

private static async Task SaveDynamicPage(
    IApi api,
    Type runtimePageType,
    PageBase page)
{
    var methods =
        api.Pages
            .GetType()
            .GetMethods()
            .Where(method =>
                method.Name == "SaveAsync"
            )
            .ToList();


    MethodInfo? selectedMethod =
        null;


    // ---------------------------------------
    // First look for generic SaveAsync<T>
    // ---------------------------------------

    foreach (
        var method in methods
    )
    {
        if (
            !method.IsGenericMethodDefinition
        )
        {
            continue;
        }


        var parameters =
            method.GetParameters();


        if (
            parameters.Length < 1
        )
        {
            continue;
        }


        selectedMethod =
            method;

        break;
    }


    if (
        selectedMethod is null
    )
    {
        throw new InvalidOperationException(
            "Could not find Piranha Pages.SaveAsync<T>()."
        );
    }


    // ---------------------------------------
    // Make:
    //
    // SaveAsync<SimplePage>
    // SaveAsync<ContactPage>
    // etc.
    // ---------------------------------------

    var genericSaveMethod =
        selectedMethod
            .MakeGenericMethod(
                runtimePageType
            );


    var saveParameters =
        genericSaveMethod
            .GetParameters();


    var saveArguments =
        new object?[
            saveParameters.Length
        ];


    saveArguments[0] =
        page;


    for (
        var i = 1;
        i < saveParameters.Length;
        i++
    )
    {
        if (
            saveParameters[i]
                .HasDefaultValue
        )
        {
            saveArguments[i] =
                saveParameters[i]
                    .DefaultValue;
        }
        else
        {
            saveArguments[i] =
                null;
        }
    }


    var saveResult =
        genericSaveMethod
            .Invoke(
                api.Pages,
                saveArguments
            );


    if (
        saveResult is Task saveTask
    )
    {
        await saveTask;
    }
    else
    {
        throw new InvalidOperationException(
            "SaveAsync did not return a Task."
        );
    }
}


// =========================================================
// INTERNAL TYPE USED BY THE HELPERS
// =========================================================

private sealed class PageTypeInfo
{
    public required Type Type
    {
        get;
        init;
    }

    public required string DisplayName
    {
        get;
        init;
    }
}


    // =========================================================
    // LIST PAGES
    // =========================================================

    [McpServerTool(
        Name = "list_pages",
        ReadOnly = true,
        Destructive = false
    )]
    [Description(
        "Lists all existing Piranha pages with their IDs, titles, slugs, and URLs. Use this when the user needs to choose or link to another existing page."
    )]
    public static async Task<string> ListPages(
        IApi api)
    {
        var pages =
            await api.Pages.GetAllAsync();

        var items =
            pages
                .OrderBy(page => page.Title)
                .Select(page => new
                {
                    id = page.Id,
                    title = page.Title,
                    slug = page.Slug,
                    url = string.IsNullOrWhiteSpace(page.Slug)
                        ? "/"
                        : "/" + page.Slug.TrimStart('/')
                })
                .ToList();

        return JsonSerializer.Serialize(new
        {
            success = true,
            count = items.Count,
            pages = items
        });
    }

    // =========================================================
    // SEARCH PAGES
    // =========================================================

    [McpServerTool(
        Name = "search_pages",
        ReadOnly = true,
        Destructive = false
    )]
    [Description(
        "Searches existing Piranha pages by title or slug. Use this before creating a button or internal page link when the user refers to a page by name."
    )]
    public static async Task<string> SearchPages(
        [Description("Page title or slug search text, for example 'application', 'about', or 'contact'.")]
        string query,
        IApi api)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return JsonSerializer.Serialize(new
            {
                success = false,
                message = "Search query cannot be empty."
            });
        }

        var normalized = query.Trim();
        var pages = await api.Pages.GetAllAsync();

        var matches =
            pages
                .Where(page =>
                    (page.Title ?? string.Empty).Contains(normalized, StringComparison.OrdinalIgnoreCase) ||
                    (page.Slug ?? string.Empty).Contains(normalized, StringComparison.OrdinalIgnoreCase))
                .OrderBy(page => page.Title)
                .Take(20)
                .Select(page => new
                {
                    id = page.Id,
                    title = page.Title,
                    slug = page.Slug,
                    url = string.IsNullOrWhiteSpace(page.Slug)
                        ? "/"
                        : "/" + page.Slug.TrimStart('/')
                })
                .ToList();

        return JsonSerializer.Serialize(new
        {
            success = true,
            query = normalized,
            count = matches.Count,
            matches
        });
    }

    // =========================================================
    // GET PAGE
    // =========================================================

    [McpServerTool(
        Name = "get_page",
        ReadOnly = true,
        Destructive = false
    )]
    [Description(
        "Gets a Piranha SimplePage by slug, including banner data and all supported blocks."
    )]
    public static async Task<string> GetPage(
        [Description("Page slug, for example hello or about-us.")]
        string slug,

        IApi api)
    {
        var page =
            await api.Pages.GetBySlugAsync<SimplePage>(slug);

        if (page is null)
        {
            return JsonSerializer.Serialize(
                new
                {
                    success = false,
                    message = $"Page '{slug}' was not found."
                }
            );
        }

        var blocks = page.Blocks
            .Select(
                (block, index) =>
                    SerializeBlock(
                        block,
                        index,
                        index.ToString()
                    )
            )
            .ToList();

        return JsonSerializer.Serialize(
            new
            {
                success = true,
                page = new
                {
                    id = page.Id,
                    title = page.Title,
                    slug = page.Slug,

                    banner = new
                    {
                        title = page.Banner?.Title?.Value,
                        subtitle = page.Banner?.Subtitle?.Value,
                        backgroundImage =
                            page.Banner?
                                .BackgroundImage?
                                .Media?
                                .PublicUrl?
                                .Replace("~/", "/"),
                        buttonText = page.Banner?.ButtonText?.Value,
                        buttonLink = page.Banner?.ButtonLink?.Value
                    },

                    blocks
                }
            }
        );
    }


    // =========================================================
    // UPDATE BANNER
    // =========================================================

    [McpServerTool(
        Name = "update_banner",
        ReadOnly = false,
        Destructive = false
    )]
    [Description(
        "Updates the banner of an existing Piranha SimplePage."
    )]
    public static async Task<string> UpdateBanner(
        [Description("Page slug.")]
        string slug,

        [Description("New banner title.")]
        string title,

        [Description("New banner subtitle.")]
        string subtitle,

        [Description("New button text.")]
        string buttonText,

        [Description("New button link.")]
        string buttonLink,

        IApi api)
    {
        var page =
            await api.Pages.GetBySlugAsync<SimplePage>(slug);

        if (page is null)
        {
            return $"Page '{slug}' was not found.";
        }

        page.Banner ??=
            new SimplePage.BannerRegion();

        page.Banner.Title ??=
            new StringField();

        page.Banner.Subtitle ??=
            new TextField();

        page.Banner.ButtonText ??=
            new StringField();

        page.Banner.ButtonLink ??=
            new StringField();

        page.Banner.BackgroundImage ??=
            new ImageField();

        page.Banner.Title.Value = title;
        page.Banner.Subtitle.Value = subtitle;
        page.Banner.ButtonText.Value = buttonText;
        page.Banner.ButtonLink.Value = buttonLink;

        await api.Pages.SaveAsync(page);

        return
            $"Banner for page '{slug}' was updated successfully.";
    }


    // =========================================================
    // ADD TEXT BLOCK
    // =========================================================

    [McpServerTool(
        Name = "add_text_block",
        ReadOnly = false,
        Destructive = false
    )]
    [Description(
        "Adds a TextBlock to the top level of an existing Piranha page. To add a TextBlock inside a ColumnBlock, use add_block_to_group."
    )]
    public static async Task<string> AddTextBlock(
        [Description("Page slug.")]
        string slug,

        [Description("Text content.")]
        string content,

        IApi api)
    {
        var page =
            await api.Pages.GetBySlugAsync<SimplePage>(slug);

        if (page is null)
        {
            return $"Page '{slug}' was not found.";
        }

        page.Blocks.Add(
            new TextBlock
            {
                Body = new TextField
                {
                    Value = content
                }
            }
        );

        await api.Pages.SaveAsync(page);

        return
            $"Text block added to page '{slug}'.";
    }


    // =========================================================
    // ADD HTML BLOCK
    // =========================================================

    [McpServerTool(
        Name = "add_html_block",
        ReadOnly = false,
        Destructive = false
    )]
    [Description(
        "Adds an HTML content block to an existing Piranha page."
    )]
    public static async Task<string> AddHtmlBlock(
        [Description("Page slug.")]
        string slug,

        [Description("HTML content.")]
        string html,

        IApi api)
    {
        var page =
            await api.Pages.GetBySlugAsync<SimplePage>(slug);

        if (page is null)
        {
            return $"Page '{slug}' was not found.";
        }

        page.Blocks.Add(
            new HtmlBlock
            {
                Body = new HtmlField
                {
                    Value = html
                }
            }
        );

        await api.Pages.SaveAsync(page);

        return
            $"HTML block added to page '{slug}'.";
    }


    // =========================================================
    // ADD BUTTON BLOCK
    // =========================================================

    [McpServerTool(
        Name = "add_button_block",
        ReadOnly = false,
        Destructive = false
    )]
    [Description(
        "Adds a ButtonBlock to a page. For an internal Piranha page, use search_pages first and provide targetPageId. For a direct URL/path such as https://example.com or /checkout, provide url instead. Exactly one of targetPageId or url must be provided."
    )]
    public static async Task<string> AddButtonBlock(
        string slug,
        string text,
        string? targetPageId,
        string? url,
        bool openInNewTab,
        IApi api)
    {
        var page = await api.Pages.GetBySlugAsync<SimplePage>(slug);
        if (page is null) return $"Page '{slug}' was not found.";

        targetPageId = NormalizeNullString(targetPageId);
        url = NormalizeNullString(url);

        if (!TryResolveButtonTarget(targetPageId, url, out var parsedTargetPageId, out var targetError))
            return targetError;

        if (parsedTargetPageId.HasValue)
        {
            var targetPage = await api.Pages.GetByIdAsync<Piranha.Models.PageBase>(parsedTargetPageId.Value);
            if (targetPage is null) return $"Target page '{parsedTargetPageId.Value}' was not found.";
        }

        page.Blocks.Add(CreateButtonBlock(text, parsedTargetPageId, url, openInNewTab));
        await api.Pages.SaveAsync(page);
        return $"Button '{text}' added to page '{slug}'.";
    }

    // =========================================================
    // ADD BUTTON TO GROUP
    // =========================================================

    [McpServerTool(
        Name = "add_button_to_group",
        ReadOnly = false,
        Destructive = false
    )]
    [Description(
        "Adds a ButtonBlock inside an existing ColumnBlock or other supported group. For an internal Piranha page, use search_pages first and provide targetPageId. For a direct URL/path, provide url instead. Exactly one of targetPageId or url must be provided."
    )]
    public static async Task<string> AddButtonToGroup(
        string slug,
        string groupPath,
        string text,
        string? targetPageId,
        string? url,
        bool openInNewTab,
        IApi api)
    {
        var page = await api.Pages.GetBySlugAsync<SimplePage>(slug);
        if (page is null) return $"Page '{slug}' was not found.";

        if (!TryResolveBlock(page.Blocks, groupPath, out var groupBlock, out _, out _, out var pathError))
            return pathError;

        var childList = GetChildBlocks(groupBlock);
        if (childList is null)
            return $"Block '{groupPath}' ({groupBlock.GetType().Name}) is not a supported group block.";

        if (groupBlock is ImageGalleryBlock)
            return "ImageGalleryBlock only accepts ImageBlock children. A button cannot be added to an image gallery.";

        targetPageId = NormalizeNullString(targetPageId);
        url = NormalizeNullString(url);

        if (!TryResolveButtonTarget(targetPageId, url, out var parsedTargetPageId, out var targetError))
            return targetError;

        if (parsedTargetPageId.HasValue)
        {
            var targetPage = await api.Pages.GetByIdAsync<Piranha.Models.PageBase>(parsedTargetPageId.Value);
            if (targetPage is null) return $"Target page '{parsedTargetPageId.Value}' was not found.";
        }

        childList.Add(CreateButtonBlock(text, parsedTargetPageId, url, openInNewTab));
        await api.Pages.SaveAsync(page);
        var childPath = $"{groupPath}/{childList.Count - 1}";
        return $"Button '{text}' added to group '{groupPath}' at child path '{childPath}' on page '{slug}'.";
    }

    // =========================================================
    // UPDATE BUTTON BLOCK
    // =========================================================

    [McpServerTool(
        Name = "update_button_block",
        ReadOnly = false,
        Destructive = false
    )]
    [Description(
        "Updates an existing ButtonBlock by block path. The destination can be either an internal Piranha page (targetPageId) or a direct URL/path (url). Exactly one target type must be provided."
    )]
    public static async Task<string> UpdateButtonBlock(
        string slug,
        string blockPath,
        string text,
        string? targetPageId,
        string? url,
        bool openInNewTab,
        IApi api)
    {
        var page = await api.Pages.GetBySlugAsync<SimplePage>(slug);
        if (page is null) return $"Page '{slug}' was not found.";

        if (!TryResolveBlock(page.Blocks, blockPath, out var block, out _, out _, out var pathError))
            return pathError;

        if (block is not ButtonBlock buttonBlock)
            return $"Block '{blockPath}' is {block.GetType().Name}, not ButtonBlock.";

        targetPageId = NormalizeNullString(targetPageId);
        url = NormalizeNullString(url);

        if (!TryResolveButtonTarget(targetPageId, url, out var parsedTargetPageId, out var targetError))
            return targetError;

        if (parsedTargetPageId.HasValue)
        {
            var targetPage = await api.Pages.GetByIdAsync<Piranha.Models.PageBase>(parsedTargetPageId.Value);
            if (targetPage is null) return $"Target page '{parsedTargetPageId.Value}' was not found.";
        }

        buttonBlock.Text ??= new StringField();
        buttonBlock.TargetPage ??= new PageField();
        buttonBlock.Url ??= new StringField();
        buttonBlock.OpenInNewTab ??= new CheckBoxField();

        buttonBlock.Text.Value = text;
        buttonBlock.TargetPage.Id = parsedTargetPageId;
        buttonBlock.Url.Value = url;
        buttonBlock.OpenInNewTab.Value = openInNewTab;

        await api.Pages.SaveAsync(page);
        return $"Button block '{blockPath}' updated on page '{slug}'.";
    }

    // =========================================================
    // LIST BUTTON LINKS
    // =========================================================

    [McpServerTool(
        Name = "list_button_links",
        ReadOnly = true,
        Destructive = false
    )]
    [Description(
        "Lists all ButtonBlocks on a page, including nested buttons, their block paths, button text, internal target page IDs, direct URLs, and open-in-new-tab settings."
    )]
    public static async Task<string> ListButtonLinks(
        string slug,
        IApi api)
    {
        var page = await api.Pages.GetBySlugAsync<SimplePage>(slug);
        if (page is null)
        {
            return JsonSerializer.Serialize(new
            {
                success = false,
                message = $"Page '{slug}' was not found."
            });
        }

        var links = new List<object>();
        CollectButtonLinks(page.Blocks, null, links);

        return JsonSerializer.Serialize(new
        {
            success = true,
            slug,
            count = links.Count,
            links
        });
    }

    // =========================================================
    // ADD QUOTE BLOCK
    // =========================================================

    [McpServerTool(
        Name = "add_quote_block",
        ReadOnly = false,
        Destructive = false
    )]
    [Description(
        "Adds a quote block to an existing Piranha page."
    )]
    public static async Task<string> AddQuoteBlock(
        [Description("Page slug.")]
        string slug,

        [Description("Quote text.")]
        string quote,

        [Description("Quote author. Use an empty string if no author is needed.")]
        string author,

        IApi api)
    {
        var page =
            await api.Pages.GetBySlugAsync<SimplePage>(slug);

        if (page is null)
        {
            return $"Page '{slug}' was not found.";
        }

        page.Blocks.Add(
            new QuoteBlock
            {
                Body = new TextField
                {
                    Value = quote
                },

                Author = new StringField
                {
                    Value = author
                }
            }
        );

        await api.Pages.SaveAsync(page);

        return
            $"Quote block added to page '{slug}'.";
    }

    [McpServerTool(
    Name = "delete_media",
    ReadOnly = false,
    Destructive = true
    )]
    [Description("Deletes a media item from Piranha.")]
    public static async Task<string> DeleteMedia(
        [Description("Existing Piranha Media GUID.")]
        Guid mediaId,
        IApi api)
    {
        var media = await api.Media.GetByIdAsync(mediaId);

        if (media is null)
        {
            return $"Media '{mediaId}' was not found.";
        }

        await api.Media.DeleteAsync(mediaId);

        return $"Media '{mediaId}' was deleted successfully.";
    }


    // =========================================================
    // ADD SEPARATOR BLOCK
    // =========================================================

    [McpServerTool(
        Name = "add_separator",
        ReadOnly = false,
        Destructive = false
    )]
    [Description(
        "Adds a separator block to an existing Piranha page."
    )]
    public static async Task<string> AddSeparator(
        [Description("Page slug.")]
        string slug,

        IApi api)
    {
        var page =
            await api.Pages.GetBySlugAsync<SimplePage>(slug);

        if (page is null)
        {
            return $"Page '{slug}' was not found.";
        }

        page.Blocks.Add(
            new SeparatorBlock()
        );

        await api.Pages.SaveAsync(page);

        return
            $"Separator added to page '{slug}'.";
    }


    // =========================================================
    // ADD MEDIA BLOCK
    // ImageBlock / AudioBlock / VideoBlock
    // =========================================================

    [McpServerTool(
        Name = "add_media_block",
        ReadOnly = false,
        Destructive = false
    )]
    [Description(
        "Adds an image, audio, or video block. If the user only asks to add an ImageBlock and does not explicitly choose an existing image, create an empty ImageBlock by passing mediaId as null. Do not search for or choose media automatically."
    )]
    public static async Task<string> AddMediaBlock(
        [Description("Page slug.")]
        string slug,

        [Description("Media block type: image, audio, or video.")]
        string mediaType,

        [Description(
            "Optional existing Piranha Media GUID. Pass null when the user only asks to add an empty image/audio/video block. Only provide a media ID when the user explicitly selected or requested an existing media item."
        )]
        Guid? mediaId,

        IApi api)
    {
        var page =
            await api.Pages.GetBySlugAsync<SimplePage>(slug);

        if (page is null)
        {
            return $"Page '{slug}' was not found.";
        }

        Block block =
            mediaType.Trim().ToLowerInvariant() switch
            {
                "image" =>
                    new ImageBlock
                    {
                        Body = new ImageField
                        {
                            Id = mediaId
                        }
                    },

                "audio" =>
                    new AudioBlock
                    {
                        Body = new AudioField
                        {
                            Id = mediaId
                        }
                    },

                "video" =>
                    new VideoBlock
                    {
                        Body = new VideoField
                        {
                            Id = mediaId
                        }
                    },

                _ =>
                    throw new ArgumentException(
                        "mediaType must be image, audio, or video."
                    )
            };

        page.Blocks.Add(block);

        await api.Pages.SaveAsync(page);

        return
            $"{mediaType} block added to page '{slug}'.";
    }


    // =========================================================
    // ADD REFERENCE BLOCK
    // PageBlock / PostBlock
    // =========================================================

    [McpServerTool(
        Name = "add_reference_block",
        ReadOnly = false,
        Destructive = false
    )]
    [Description(
        "Adds a PageBlock or PostBlock that references an existing Piranha page or post by ID."
    )]
    public static async Task<string> AddReferenceBlock(
        [Description("Page slug where the block should be added.")]
        string slug,

        [Description("Reference type: page or post.")]
        string referenceType,

        [Description("GUID of the Piranha page or post to reference.")]
        Guid referenceId,

        IApi api)
    {
        var page =
            await api.Pages.GetBySlugAsync<SimplePage>(slug);

        if (page is null)
        {
            return $"Page '{slug}' was not found.";
        }

        Block block =
            referenceType.Trim().ToLowerInvariant() switch
            {
                "page" =>
                    new PageBlock
                    {
                        Body = new PageField
                        {
                            Id = referenceId
                        }
                    },

                "post" =>
                    new PostBlock
                    {
                        Body = new PostField
                        {
                            Id = referenceId
                        }
                    },

                _ =>
                    throw new ArgumentException(
                        "referenceType must be page or post."
                    )
            };

        page.Blocks.Add(block);

        await api.Pages.SaveAsync(page);

        return
            $"{referenceType} reference block added to page '{slug}'.";
    }


    // =========================================================
    // ADD COLUMN BLOCK
    //
    // Each child defines its own block type.
    // The ColumnBlock can therefore contain mixed child blocks.
    // =========================================================

    [McpServerTool(
        Name = "add_column_block",
        ReadOnly = false,
        Destructive = false
    )]
    [Description(
        "Adds a ColumnBlock with user-defined child block types. Each child can independently be text, html/content, quote, separator, image, audio, video, page, or post."
    )]
    public static async Task<string> AddColumnBlock(
        [Description("Page slug.")]
        string slug,

        [Description(
            "Child block definitions. Each item specifies its own Type and the values needed for that type."
        )]
        ColumnChildInput[] children,

        IApi api)
    {
        var page =
            await api.Pages.GetBySlugAsync<SimplePage>(slug);

        if (page is null)
        {
            return $"Page '{slug}' was not found.";
        }

        if (children is null ||
            children.Length == 0)
        {
            return
                "At least one child block is required.";
        }

        var childBlocks =
            new List<Block>();

        for (var i = 0;
             i < children.Length;
             i++)
        {
            var input =
                children[i];

            if (!TryCreateChildBlock(
                    input.Type,
                    input.Content,
                    input.Author,
                    input.ResourceId,
                    out var child,
                    out var error))
            {
                return
                    $"Column child {i} is invalid: {error}";
            }

            childBlocks.Add(child);
        }

        var block =
            new ColumnBlock
            {
                Items =
                    childBlocks
            };

        page.Blocks.Add(block);

        await api.Pages.SaveAsync(page);

        var summary =
            string.Join(
                ", ",
                childBlocks.Select(
                    child =>
                        child.GetType().Name
                )
            );

        return
            $"ColumnBlock with {childBlocks.Count} child block(s) added to page '{slug}': {summary}.";
    }


    // =========================================================
    // ADD BLOCK TO GROUP
    //
    // Use this when adding a child block inside an existing
    // ColumnBlock (or another supported BlockGroup).
    //
    // Example:
    //   groupPath = "3"
    //   blockType = "text"
    //
    // adds a TextBlock inside page.Blocks[3].
    // =========================================================

    [McpServerTool(
        Name = "add_block_to_group",
        ReadOnly = false,
        Destructive = false
    )]
    [Description(
        "Adds a child block inside an existing group block such as ColumnBlock. groupPath identifies the group, for example '3'. Supported blockType values: text, html/content, quote, separator, image, audio, video, page, post."
    )]
    public static async Task<string> AddBlockToGroup(
        [Description("Page slug.")]
        string slug,

        [Description(
            "Path of the target group block, for example '3' or '3/1'."
        )]
        string groupPath,

        [Description(
            "Child block type: text, html, content, quote, separator, image, audio, video, page, or post."
        )]
        string blockType,

        [Description(
            "Text/HTML/quote content. Required for text/html/quote; otherwise null."
        )]
        string? content,

        [Description(
            "Quote author. Only used for quote blocks; otherwise null."
        )]
        string? author,

        [Description(
            "Media/Page/Post GUID as a string. Required for image/audio/video/page/post; otherwise null."
        )]
        string? resourceId,

        IApi api)
    {
        var page =
            await api.Pages.GetBySlugAsync<SimplePage>(slug);

        if (page is null)
        {
            return $"Page '{slug}' was not found.";
        }

        if (!TryResolveBlock(
                page.Blocks,
                groupPath,
                out var groupBlock,
                out _,
                out _,
                out var pathError))
        {
            return pathError;
        }

        var childList =
            GetChildBlocks(groupBlock);

        if (childList is null)
        {
            return
                $"Block '{groupPath}' ({groupBlock.GetType().Name}) is not a supported group block.";
        }

        content =
            NormalizeNullString(content);

        author =
            NormalizeNullString(author);

        resourceId =
            NormalizeNullString(resourceId);

        var normalizedType =
            blockType
                .Trim()
                .ToLowerInvariant();

        // ImageGalleryBlock is intentionally restricted to images.
        if (groupBlock is ImageGalleryBlock &&
            normalizedType != "image")
        {
            return
                "ImageGalleryBlock only accepts ImageBlock children. " +
                "Use blockType 'image'.";
        }

        Block child;

        switch (normalizedType)
        {
            case "text":
                if (content is null)
                {
                    return "content is required for blockType 'text'.";
                }

                child =
                    new TextBlock
                    {
                        Body =
                            new TextField
                            {
                                Value = content
                            }
                    };
                break;

            case "html":
            case "content":
                if (content is null)
                {
                    return "content is required for blockType 'html/content'.";
                }

                child =
                    new HtmlBlock
                    {
                        Body =
                            new HtmlField
                            {
                                Value = content
                            }
                    };
                break;

            case "quote":
                if (content is null)
                {
                    return "content is required for blockType 'quote'.";
                }

                child =
                    new QuoteBlock
                    {
                        Body =
                            new TextField
                            {
                                Value = content
                            },

                        Author =
                            new StringField
                            {
                                Value = author ?? string.Empty
                            }
                    };
                break;

            case "separator":
                child =
                    new SeparatorBlock();
                break;

            case "image":
                if (string.IsNullOrWhiteSpace(resourceId))
                {
                    child =
                        new ImageBlock
                        {
                            Body =
                                new ImageField()
                        };

                    break;
                }

                if (!Guid.TryParse(
                        resourceId,
                        out var imageId))
                {
                    return
                        "resourceId must be a valid Piranha Media GUID for blockType 'image', or null/empty for an empty ImageBlock.";
                }

                child =
                    new ImageBlock
                    {
                        Body =
                            new ImageField
                            {
                                Id = imageId
                            }
                    };
                break;

            case "audio":
                if (!Guid.TryParse(
                        resourceId,
                        out var audioId))
                {
                    return
                        "resourceId must be a valid Piranha Media GUID for blockType 'audio'.";
                }

                child =
                    new AudioBlock
                    {
                        Body =
                            new AudioField
                            {
                                Id = audioId
                            }
                    };
                break;

            case "video":
                if (!Guid.TryParse(
                        resourceId,
                        out var videoId))
                {
                    return
                        "resourceId must be a valid Piranha Media GUID for blockType 'video'.";
                }

                child =
                    new VideoBlock
                    {
                        Body =
                            new VideoField
                            {
                                Id = videoId
                            }
                    };
                break;

            case "page":
                if (!Guid.TryParse(
                        resourceId,
                        out var pageId))
                {
                    return
                        "resourceId must be a valid Piranha Page GUID for blockType 'page'.";
                }

                child =
                    new PageBlock
                    {
                        Body =
                            new PageField
                            {
                                Id = pageId
                            }
                    };
                break;

            case "post":
                if (!Guid.TryParse(
                        resourceId,
                        out var postId))
                {
                    return
                        "resourceId must be a valid Piranha Post GUID for blockType 'post'.";
                }

                child =
                    new PostBlock
                    {
                        Body =
                            new PostField
                            {
                                Id = postId
                            }
                    };
                break;

            default:
                return
                    $"Unsupported blockType '{blockType}'. " +
                    "Use text, html/content, quote, separator, image, audio, video, page, or post.";
        }

        childList.Add(child);

        await api.Pages.SaveAsync(page);

        var childPath =
            $"{groupPath}/{childList.Count - 1}";

        return
            $"{child.GetType().Name} added to group '{groupPath}' " +
            $"at child path '{childPath}' on page '{slug}'.";
    }


    // =========================================================
    // ADD IMAGE GALLERY BLOCK
    // =========================================================

    [McpServerTool(
    Name = "add_gallery_block",
    ReadOnly = false,
    Destructive = false
    )]
    [Description(
        "Adds an ImageGalleryBlock. If the user only asks to add a gallery block, pass an empty mediaIds array and create an empty gallery. Do not search for or choose images automatically. Only use existing images when the user explicitly asks to include specific media."
    )]
    public static async Task<string> AddGalleryBlock(
        [Description("Page slug.")]
        string slug,

        [Description(
            "Existing Piranha Media GUIDs to include in the gallery. Pass an empty array [] to create an empty gallery. Only provide IDs when the user explicitly asks to use existing images."
        )]
        Guid[] mediaIds,

        IApi api)
    {
        var page =
            await api.Pages
                .GetBySlugAsync<SimplePage>(slug);

        if (page is null)
        {
            return
                $"Page '{slug}' was not found.";
        }


        var block =
            new ImageGalleryBlock
            {
                Items =
                    mediaIds
                        .Select(
                            mediaId =>
                                (Block)new ImageBlock
                                {
                                    Body =
                                        new ImageField
                                        {
                                            Id = mediaId
                                        }
                                }
                        )
                        .ToList()
            };


        page.Blocks.Add(block);

        await api.Pages.SaveAsync(page);


        if (mediaIds.Length == 0)
        {
            return
                $"Empty ImageGalleryBlock added to page '{slug}'.";
        }

        return
            $"Gallery block with {mediaIds.Length} image(s) added to page '{slug}'.";
    }


    // =========================================================
    // UPDATE BLOCK
    // Supports top-level and nested group children.
    //
    // Examples:
    //   "2"     -> page.Blocks[2]
    //   "2/1"   -> child 1 inside group block 2
    //   "2/1/0" -> deeper nested child
    // =========================================================

    [McpServerTool(
        Name = "update_block",
        ReadOnly = false,
        Destructive = false
    )]
    [Description(
        "Updates a block by hierarchical block path. Use '2' for a top-level block or '2/1' for child 1 inside group block 2."
    )]
    public static async Task<string> UpdateBlock(
        [Description("Page slug.")]
        string slug,

        [Description(
            "Hierarchical block path, for example '2' or '2/1'."
        )]
        string blockPath,

        [Description("New text/HTML/quote content, or null when not applicable.")]
        string? content,

        [Description("New quote author, or null when not applicable.")]
        string? author,

        [Description(
            "New Media/Page/Post GUID as a string, or null when not applicable."
        )]
        string? resourceId,

        IApi api)
    {
        var page =
            await api.Pages.GetBySlugAsync<SimplePage>(slug);

        if (page is null)
        {
            return $"Page '{slug}' was not found.";
        }

        if (!TryResolveBlock(
                page.Blocks,
                blockPath,
                out var block,
                out _,
                out _,
                out var pathError))
        {
            return pathError;
        }

        content = NormalizeNullString(content);
        author = NormalizeNullString(author);
        resourceId = NormalizeNullString(resourceId);

        var requiresResourceId =
            block is ImageBlock
            or AudioBlock
            or VideoBlock
            or PageBlock
            or PostBlock;

        Guid parsedResourceId = Guid.Empty;

        if (requiresResourceId &&
            !Guid.TryParse(resourceId, out parsedResourceId))
        {
            return
                $"resourceId must be a valid GUID for {block.GetType().Name}. " +
                "Use a real Piranha Media/Page/Post ID.";
        }

        switch (block)
        {
            case TextBlock textBlock:
                if (content is null)
                {
                    return "content is required for TextBlock.";
                }

                textBlock.Body ??= new TextField();
                textBlock.Body.Value = content;
                break;

            case HtmlBlock htmlBlock:
                if (content is null)
                {
                    return "content is required for HtmlBlock.";
                }

                htmlBlock.Body ??= new HtmlField();
                htmlBlock.Body.Value = content;
                break;

            case QuoteBlock quoteBlock:
                if (content is not null)
                {
                    quoteBlock.Body ??= new TextField();
                    quoteBlock.Body.Value = content;
                }

                if (author is not null)
                {
                    quoteBlock.Author ??= new StringField();
                    quoteBlock.Author.Value = author;
                }

                if (content is null && author is null)
                {
                    return "content or author is required for QuoteBlock.";
                }

                break;

            case ImageBlock imageBlock:
                imageBlock.Body ??= new ImageField();
                imageBlock.Body.Id = parsedResourceId;
                break;

            case AudioBlock audioBlock:
                audioBlock.Body ??= new AudioField();
                audioBlock.Body.Id = parsedResourceId;
                break;

            case VideoBlock videoBlock:
                videoBlock.Body ??= new VideoField();
                videoBlock.Body.Id = parsedResourceId;
                break;

            case PageBlock pageBlock:
                pageBlock.Body ??= new PageField();
                pageBlock.Body.Id = parsedResourceId;
                break;

            case PostBlock postBlock:
                postBlock.Body ??= new PostField();
                postBlock.Body.Id = parsedResourceId;
                break;

            case SeparatorBlock:
                return "SeparatorBlock has no editable content.";

            case ColumnBlock:
                return
                    "ColumnBlock is a group container. Update one of its children with a path such as '2/1'.";

            case ImageGalleryBlock:
                return
                    "ImageGalleryBlock is a group container. Update one of its child images with a path such as '2/1'.";

            default:
                return
                    $"Block type '{block.GetType().Name}' is not supported by update_block.";
        }

        await api.Pages.SaveAsync(page);

        return
            $"Block '{blockPath}' ({block.GetType().Name}) updated on page '{slug}'.";
    }


    // =========================================================
    // DELETE BLOCK
    // Supports top-level and nested group children.
    // =========================================================

    [McpServerTool(
        Name = "delete_block",
        ReadOnly = false,
        Destructive = true
    )]
    [Description(
        "Deletes a block by hierarchical path. Example: '2' deletes top-level block 2; '2/1' deletes child 1 inside group block 2."
    )]
    public static async Task<string> DeleteBlock(
        [Description("Page slug.")]
        string slug,

        [Description(
            "Hierarchical block path, for example '2' or '2/1'."
        )]
        string blockPath,

        IApi api)
    {
        var page =
            await api.Pages.GetBySlugAsync<SimplePage>(slug);

        if (page is null)
        {
            return $"Page '{slug}' was not found.";
        }

        if (!TryResolveBlock(
                page.Blocks,
                blockPath,
                out var block,
                out var parentList,
                out var index,
                out var pathError))
        {
            return pathError;
        }

        var type =
            block.GetType().Name;

        parentList.RemoveAt(index);

        await api.Pages.SaveAsync(page);

        return
            $"Block '{blockPath}' ({type}) deleted from page '{slug}'.";
    }


    // =========================================================
    // MOVE / REORDER BLOCK
    // Supports top-level and nested group children.
    //
    // fromPath = existing block
    // toPath   = final destination position
    //
    // Examples:
    //   from "2/1" -> to "2/0"
    //   from "3"   -> to "1/0"
    // =========================================================

    [McpServerTool(
        Name = "move_block",
        ReadOnly = false,
        Destructive = false
    )]
    [Description(
        "Moves a block using hierarchical paths. fromPath identifies the existing block; toPath identifies the final insertion position."
    )]
    public static async Task<string> MoveBlock(
        [Description("Page slug.")]
        string slug,

        [Description(
            "Existing block path, for example '2' or '2/1'."
        )]
        string fromPath,

        [Description(
            "Destination position path, for example '1' for root index 1 or '2/0' for child index 0 inside group block 2."
        )]
        string toPath,

        IApi api)
    {
        var page =
            await api.Pages.GetBySlugAsync<SimplePage>(slug);

        if (page is null)
        {
            return $"Page '{slug}' was not found.";
        }

        if (!TryResolveBlock(
                page.Blocks,
                fromPath,
                out var block,
                out var sourceParent,
                out var sourceIndex,
                out var fromError))
        {
            return fromError;
        }

        if (!TryResolveDestination(
                page.Blocks,
                toPath,
                out var destinationParent,
                out var destinationIndex,
                out var toError))
        {
            return toError;
        }

        if (GetChildBlocks(block) is not null &&
            IsListInsideBlock(
                block,
                destinationParent))
        {
            return
                "A group block cannot be moved into itself or one of its own descendants.";
        }

        sourceParent.RemoveAt(sourceIndex);

        if (destinationIndex < 0 ||
            destinationIndex > destinationParent.Count)
        {
            sourceParent.Insert(
                Math.Min(
                    sourceIndex,
                    sourceParent.Count
                ),
                block
            );

            return
                $"Destination index {destinationIndex} is invalid after removing the source block. " +
                $"Destination container currently has {destinationParent.Count} block(s).";
        }

        destinationParent.Insert(
            destinationIndex,
            block
        );

        await api.Pages.SaveAsync(page);

        return
            $"Block moved from '{fromPath}' to '{toPath}' on page '{slug}'.";
    }


    // =========================================================
    // PRIVATE HELPERS
    // =========================================================

    private static bool TryCreateChildBlock(
        string blockType,
        string? content,
        string? author,
        string? resourceId,
        out Block child,
        out string error)
    {
        child = null!;
        error = string.Empty;

        content =
            NormalizeNullString(content);

        author =
            NormalizeNullString(author);

        resourceId =
            NormalizeNullString(resourceId);

        if (string.IsNullOrWhiteSpace(
                blockType))
        {
            error =
                "Type is required.";

            return false;
        }

        var normalizedType =
            blockType
                .Trim()
                .ToLowerInvariant();

        switch (normalizedType)
        {
            case "text":
                if (content is null)
                {
                    error =
                        "Content is required for type 'text'.";

                    return false;
                }

                child =
                    new TextBlock
                    {
                        Body =
                            new TextField
                            {
                                Value = content
                            }
                    };

                return true;

            case "html":
            case "content":
                if (content is null)
                {
                    error =
                        "Content is required for type 'html/content'.";

                    return false;
                }

                child =
                    new HtmlBlock
                    {
                        Body =
                            new HtmlField
                            {
                                Value = content
                            }
                    };

                return true;

            case "quote":
                if (content is null)
                {
                    error =
                        "Content is required for type 'quote'.";

                    return false;
                }

                child =
                    new QuoteBlock
                    {
                        Body =
                            new TextField
                            {
                                Value = content
                            },

                        Author =
                            new StringField
                            {
                                Value =
                                    author
                                    ?? string.Empty
                            }
                    };

                return true;

            case "separator":
                child =
                    new SeparatorBlock();

                return true;

            case "image":
                if (string.IsNullOrWhiteSpace(resourceId))
                {
                    child =
                        new ImageBlock
                        {
                            Body =
                                new ImageField()
                        };

                    return true;
                }

                if (!Guid.TryParse(
                        resourceId,
                        out var imageId))
                {
                    error =
                        "ResourceId must be a valid Piranha Media GUID for type 'image', or null/empty for an empty ImageBlock.";

                    return false;
                }

                child =
                    new ImageBlock
                    {
                        Body =
                            new ImageField
                            {
                                Id = imageId
                            }
                    };

                return true;

            case "audio":
                if (!Guid.TryParse(
                        resourceId,
                        out var audioId))
                {
                    error =
                        "ResourceId must be a valid Piranha Media GUID for type 'audio'.";

                    return false;
                }

                child =
                    new AudioBlock
                    {
                        Body =
                            new AudioField
                            {
                                Id = audioId
                            }
                    };

                return true;

            case "video":
                if (!Guid.TryParse(
                        resourceId,
                        out var videoId))
                {
                    error =
                        "ResourceId must be a valid Piranha Media GUID for type 'video'.";

                    return false;
                }

                child =
                    new VideoBlock
                    {
                        Body =
                            new VideoField
                            {
                                Id = videoId
                            }
                    };

                return true;

            case "page":
                if (!Guid.TryParse(
                        resourceId,
                        out var pageId))
                {
                    error =
                        "ResourceId must be a valid Piranha Page GUID for type 'page'.";

                    return false;
                }

                child =
                    new PageBlock
                    {
                        Body =
                            new PageField
                            {
                                Id = pageId
                            }
                    };

                return true;

            case "post":
                if (!Guid.TryParse(
                        resourceId,
                        out var postId))
                {
                    error =
                        "ResourceId must be a valid Piranha Post GUID for type 'post'.";

                    return false;
                }

                child =
                    new PostBlock
                    {
                        Body =
                            new PostField
                            {
                                Id = postId
                            }
                    };

                return true;

            default:
                error =
                    $"Unsupported Type '{blockType}'. " +
                    "Use text, html/content, quote, separator, image, audio, video, page, or post.";

                return false;
        }
    }



    private static bool TryResolveButtonTarget(
        string? targetPageId,
        string? url,
        out Guid? parsedTargetPageId,
        out string error)
    {
        parsedTargetPageId = null;
        error = string.Empty;

        var hasTargetPageId = !string.IsNullOrWhiteSpace(targetPageId);
        var hasUrl = !string.IsNullOrWhiteSpace(url);

        if (!hasTargetPageId && !hasUrl)
        {
            error = "Either targetPageId or url is required.";
            return false;
        }

        if (hasTargetPageId && hasUrl)
        {
            error = "Provide either targetPageId or url, not both.";
            return false;
        }

        if (hasTargetPageId)
        {
            if (!Guid.TryParse(targetPageId, out var pageId))
            {
                error = "targetPageId must be a valid Piranha Page GUID.";
                return false;
            }

            parsedTargetPageId = pageId;
        }

        return true;
    }

    private static ButtonBlock CreateButtonBlock(
        string text,
        Guid? targetPageId,
        string? url,
        bool openInNewTab)
    {
        return new ButtonBlock
        {
            Text = new StringField { Value = text },
            TargetPage = new PageField { Id = targetPageId },
            Url = new StringField { Value = url },
            OpenInNewTab = new CheckBoxField { Value = openInNewTab }
        };
    }

    private static void CollectButtonLinks(
        IList<Block> blocks,
        string? parentPath,
        List<object> links)
    {
        for (var i = 0; i < blocks.Count; i++)
        {
            var block = blocks[i];
            var path = string.IsNullOrEmpty(parentPath) ? i.ToString() : $"{parentPath}/{i}";

            if (block is ButtonBlock button)
            {
                links.Add(new
                {
                    path,
                    text = button.Text?.Value,
                    targetPageId = button.TargetPage?.Id,
                    url = button.Url?.Value,
                    openInNewTab = button.OpenInNewTab?.Value ?? false
                });
            }

            var children = GetChildBlocks(block);
            if (children is not null)
                CollectButtonLinks(children, path, links);
        }
    }

    private static string? NormalizeNullString(
        string? value)
    {
        if (value is not null &&
            string.Equals(
                value.Trim(),
                "null",
                StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return value;
    }


    private static bool TryResolveBlock(
        IList<Block> rootBlocks,
        string blockPath,
        out Block block,
        out IList<Block> parentList,
        out int index,
        out string error)
    {
        block = null!;
        parentList = rootBlocks;
        index = -1;
        error = string.Empty;

        if (!TryParseBlockPath(
                blockPath,
                out var indices,
                out error))
        {
            return false;
        }

        var currentList =
            rootBlocks;

        for (var depth = 0;
             depth < indices.Length;
             depth++)
        {
            var currentIndex =
                indices[depth];

            if (currentIndex < 0 ||
                currentIndex >= currentList.Count)
            {
                error =
                    $"Block path '{blockPath}' is invalid at segment {depth}. " +
                    $"Index {currentIndex} is outside the current container, " +
                    $"which has {currentList.Count} block(s).";

                return false;
            }

            var currentBlock =
                currentList[currentIndex];

            if (depth ==
                indices.Length - 1)
            {
                block =
                    currentBlock;

                parentList =
                    currentList;

                index =
                    currentIndex;

                return true;
            }

            var childBlocks =
                GetChildBlocks(currentBlock);

            if (childBlocks is null)
            {
                error =
                    $"Block path '{blockPath}' cannot continue after segment {depth}. " +
                    $"{currentBlock.GetType().Name} is not a supported group block.";

                return false;
            }

            currentList =
                childBlocks;
        }

        error =
            $"Block path '{blockPath}' could not be resolved.";

        return false;
    }


    private static bool TryResolveDestination(
        IList<Block> rootBlocks,
        string toPath,
        out IList<Block> destinationParent,
        out int destinationIndex,
        out string error)
    {
        destinationParent =
            rootBlocks;

        destinationIndex =
            -1;

        error =
            string.Empty;

        if (!TryParseBlockPath(
                toPath,
                out var indices,
                out error))
        {
            return false;
        }

        destinationIndex =
            indices[^1];

        var currentList =
            rootBlocks;

        for (var depth = 0;
             depth < indices.Length - 1;
             depth++)
        {
            var currentIndex =
                indices[depth];

            if (currentIndex < 0 ||
                currentIndex >= currentList.Count)
            {
                error =
                    $"Destination path '{toPath}' is invalid at segment {depth}. " +
                    $"Index {currentIndex} is outside the current container, " +
                    $"which has {currentList.Count} block(s).";

                return false;
            }

            var containerBlock =
                currentList[currentIndex];

            var childBlocks =
                GetChildBlocks(containerBlock);

            if (childBlocks is null)
            {
                error =
                    $"Destination path '{toPath}' cannot continue after segment {depth}. " +
                    $"{containerBlock.GetType().Name} is not a supported group block.";

                return false;
            }

            currentList =
                childBlocks;
        }

        if (destinationIndex < 0 ||
            destinationIndex > currentList.Count)
        {
            error =
                $"Destination index {destinationIndex} is invalid. " +
                $"The destination container has {currentList.Count} block(s). " +
                $"Valid insertion indexes are 0 through {currentList.Count}.";

            return false;
        }

        destinationParent =
            currentList;

        return true;
    }


    private static bool TryParseBlockPath(
        string blockPath,
        out int[] indices,
        out string error)
    {
        indices =
            Array.Empty<int>();

        error =
            string.Empty;

        if (string.IsNullOrWhiteSpace(
                blockPath))
        {
            error =
                "blockPath cannot be empty. Use a value such as '2' or '2/1'.";

            return false;
        }

        var parts =
            blockPath
                .Trim()
                .Split(
                    '/',
                    StringSplitOptions.RemoveEmptyEntries
                    | StringSplitOptions.TrimEntries
                );

        if (parts.Length == 0)
        {
            error =
                $"Block path '{blockPath}' is invalid.";

            return false;
        }

        var parsed =
            new int[parts.Length];

        for (var i = 0;
             i < parts.Length;
             i++)
        {
            if (!int.TryParse(
                    parts[i],
                    out var value) ||
                value < 0)
            {
                error =
                    $"Block path '{blockPath}' contains invalid segment '{parts[i]}'. " +
                    "Every segment must be a zero-based non-negative integer.";

                return false;
            }

            parsed[i] =
                value;
        }

        indices =
            parsed;

        return true;
    }


    private static IList<Block>? GetChildBlocks(
        Block block)
    {
        return block switch
        {
            ColumnBlock columnBlock =>
                columnBlock.Items,

            ImageGalleryBlock galleryBlock =>
                galleryBlock.Items,

            _ =>
                null
        };
    }


    private static bool IsListInsideBlock(
        Block block,
        IList<Block> targetList)
    {
        var children =
            GetChildBlocks(block);

        if (children is null)
        {
            return false;
        }

        if (ReferenceEquals(
                children,
                targetList))
        {
            return true;
        }

        foreach (var child in children)
        {
            if (IsListInsideBlock(
                    child,
                    targetList))
            {
                return true;
            }
        }

        return false;
    }


    private static object SerializeBlock(
        Block block,
        int index,
        string path)
    {
        return block switch
        {
            TextBlock textBlock =>
                new
                {
                    index,
                    path,
                    type = "text",
                    content =
                        textBlock.Body?.Value
                },

            HtmlBlock htmlBlock =>
                new
                {
                    index,
                    path,
                    type = "html",
                    content =
                        htmlBlock.Body?.Value
                },

            QuoteBlock quoteBlock =>
                new
                {
                    index,
                    path,
                    type = "quote",
                    content =
                        quoteBlock.Body?.Value,
                    author =
                        quoteBlock.Author?.Value
                },

            SeparatorBlock =>
                new
                {
                    index,
                    path,
                    type = "separator"
                },

            ImageBlock imageBlock =>
                new
                {
                    index,
                    path,
                    type = "image",
                    mediaId =
                        imageBlock.Body?.Id,
                    url =
                        imageBlock.Body?
                            .Media?
                            .PublicUrl?
                            .Replace("~/", "/")
                },

            AudioBlock audioBlock =>
                new
                {
                    index,
                    path,
                    type = "audio",
                    mediaId =
                        audioBlock.Body?.Id
                },

            VideoBlock videoBlock =>
                new
                {
                    index,
                    path,
                    type = "video",
                    mediaId =
                        videoBlock.Body?.Id
                },

            PageBlock pageBlock =>
                new
                {
                    index,
                    path,
                    type = "pageReference",
                    referenceId =
                        pageBlock.Body?.Id
                },

            PostBlock postBlock =>
                new
                {
                    index,
                    path,
                    type = "postReference",
                    referenceId =
                        postBlock.Body?.Id
                },

            ButtonBlock buttonBlock =>
                new
                {
                    index,
                    path,
                    type = "button",
                    text =
                        buttonBlock.Text?.Value,
                    targetPageId =
                        buttonBlock.TargetPage?.Id,
                    url =
                        buttonBlock.Url?.Value,
                    openInNewTab =
                        buttonBlock.OpenInNewTab?.Value ?? false
                },

            ColumnBlock columnBlock =>
                new
                {
                    index,
                    path,
                    type = "columns",

                    items =
                        columnBlock.Items
                            .Select(
                                (child, childIndex) =>
                                    SerializeBlock(
                                        child,
                                        childIndex,
                                        $"{path}/{childIndex}"
                                    )
                            )
                            .ToList()
                },

            ImageGalleryBlock galleryBlock =>
                new
                {
                    index,
                    path,
                    type = "gallery",

                    items =
                        galleryBlock.Items
                            .Select(
                                (child, childIndex) =>
                                    SerializeBlock(
                                        child,
                                        childIndex,
                                        $"{path}/{childIndex}"
                                    )
                            )
                            .ToList()
                },

            _ =>
                new
                {
                    index,
                    path,
                    type =
                        block.GetType().Name
                }
        };
    }
}
