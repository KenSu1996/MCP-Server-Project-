using GameStore.Api.Data;
using GameStore.Api.Endpoints;
using GameStore.Api.Models;
using GameStore.Api.Mcp;

using Microsoft.EntityFrameworkCore;

using Piranha;
using Piranha.AspNetCore.Identity.SQLite;
using Piranha.Data.EF.SQLite;
using Piranha.AttributeBuilder;
using Piranha.Extend;
using Piranha.Extend.Blocks;
using Piranha.Models;

using ModelContextProtocol.Server;

using Microsoft.Extensions.AI;
using OllamaSharp;
using GameStore.Api.Ai;

using OpenAI;
using OpenAI.Chat;
using System.ClientModel;




var builder = WebApplication.CreateBuilder(args);


// ========================================
// GameStore 
// ========================================

builder.Services.AddValidation();

builder.AddGameStoreDb();


// ========================================
// Piranha CMS Set up 
// ========================================

builder.AddPiranha(options =>
{
    // 开启 CMS
    options.UseCms();

    // 开启 Manager 后台
    options.UseManager();

    // 本地文件存储
    options.UseFileStorage(
        naming: Piranha.Local.FileStorageNaming.UniqueFolderNames
    );

    // 图片处理
    options.UseImageSharp();

    // 内存缓存
    options.UseMemoryCache();


    // 读取 appsettings.json 里面的 Piranha connection string
    var piranhaConnectionString =
        builder.Configuration.GetConnectionString("Piranha");


    // Piranha 内容数据库
    options.UseEF<SQLiteDb>(db =>
        db.UseSqlite(piranhaConnectionString)
    );


    // Piranha Manager 登录用户数据库
    options.UseIdentityWithSeed<IdentitySQLiteDb>(db =>
        db.UseSqlite(piranhaConnectionString)
    );
});

// ========================================
// MCP Server setup 
// ========================================
builder.Services
    .AddMcpServer()
    .WithHttpTransport()
    .WithTools<PiranhaTools>();

// ========================================
// Cloud AI setup 
// ========================================

builder.Services.AddSingleton<IChatClient>(_ =>
{
    var apiKey =
        // API key from https://openrouter.ai //

    var openAiClient =
        new OpenAIClient(
            new ApiKeyCredential(apiKey),
            new OpenAIClientOptions
            {
                Endpoint =
                    new Uri(
                        "https://openrouter.ai/api/v1"
                    )
            }
        );

    IChatClient openRouterClient =
        openAiClient
            .GetChatClient(
                "openrouter/free"
            )
            .AsIChatClient();

    return new ChatClientBuilder(
    openRouterClient
)
    .UseFunctionInvocation()
    .Build();
});

builder.Services.AddScoped<PiranhaAiAgent>();

// ========================================
// MVC 配置

builder.Services.AddControllersWithViews();


// ========================================
// 创建 WebApplication
// ========================================

var app = builder.Build();

app.UseStaticFiles();

// ========================================
// MCP Server endpoints
// ========================================
app.MapMcp("/mcp");


// ========================================
// Development error page
// ========================================

if (app.Environment.IsDevelopment())
{
    app.UseDeveloperExceptionPage();
}


// ========================================
// Piranha
// ========================================

app.UsePiranha(options =>
{
    // 初始化 Piranha
    App.Init(options.Api);

    var managerModule =
    App.Modules.Get<Piranha.Manager.Module>();

    managerModule.Styles.Add(
        "~/ai-manager/ai-chat.css"
    );

    managerModule.Scripts.Add(
        "~/ai-manager/ai-chat.js"
    );


    // 注册 Page Types
    new ContentTypeBuilder(options.Api)
        .AddAssembly(typeof(Program).Assembly)
        .Build();


    // ==============================
    // 注册 Piranha 自带 Blocks
    // ==============================

    App.Blocks.Register<TextBlock>();
    App.Blocks.Register<HtmlBlock>();
    App.Blocks.Register<QuoteBlock>();
    App.Blocks.Register<SeparatorBlock>();

    App.Blocks.Register<ImageBlock>();
    App.Blocks.Register<AudioBlock>();
    App.Blocks.Register<VideoBlock>();

    App.Blocks.Register<PageBlock>();
    App.Blocks.Register<PostBlock>();

    App.Blocks.Register<ColumnBlock>();
    App.Blocks.Register<ImageGalleryBlock>();
    App.Blocks.Register<ButtonBlock>();


    // Manager
    options.UseManager();

    // Login
    options.UseIdentity();
});

// ========================================
// MVC controllers
// ========================================
app.MapControllers();


// ========================================
// GameStore 原来的 Minimal API endpoints
// ========================================

app.MapGamesEndpoints();

app.MapGenresEndpoints();


// ========================================
// Piranha CMS AI endpoints
// ========================================
app.MapPost(
    "/ai/chat",
    async (
        AiRequest request,
        PiranhaAiAgent agent,
        IApi api) =>
    {
        string? slug = null;

        if (Guid.TryParse(request.PageId, out var pageId))
        {
            var page =
                await api.Pages.GetByIdAsync<PageBase>(pageId);

            slug = page?.Slug;
        }

        var reply =
            await agent.ChatAsync(
                request.Message,
                slug
            );

        return Results.Ok(
            new
            {
                reply
            }
        );
    });





// ========================================
// GameStore database migration
// ========================================

app.MigrateDb();


// ========================================
// Start application
// ========================================

app.Run();
