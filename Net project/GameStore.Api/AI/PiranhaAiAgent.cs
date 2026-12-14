using Microsoft.Extensions.AI;
using ModelContextProtocol.Client;

namespace GameStore.Api.Ai;

public class PiranhaAiAgent
{
    private readonly IChatClient _chatClient;

    public PiranhaAiAgent(IChatClient chatClient)
    {
        _chatClient = chatClient;
    }

    public async Task<string> ChatAsync(
        string userMessage,
        string? currentPageSlug)
    {
        // Connect your MCP Server
        var transport =
            new HttpClientTransport(
                new HttpClientTransportOptions
                {
                    Endpoint =
                        new Uri(
                            "http://localhost:5159/mcp"
                        )
                });

        await using var mcpClient =
            await McpClient.CreateAsync(transport);


        // retrieve the list of tools available to the AI agent from the MCP server
        var tools =
            await mcpClient.ListToolsAsync();


        var messages =
    new List<ChatMessage>
    {
        new(
            ChatRole.System,
            $"""
            You are an AI assistant inside Piranha CMS.

            Current page slug:
            {currentPageSlug ?? "none"}

            You can modify Piranha CMS only through
            the MCP tools provided to you.

            If the user asks to modify the current page,
            use the appropriate MCP tools.


            MEDIA RULES:

            If the user only asks to add an image, audio,
            video, or gallery block without requesting any
            specific media, create an empty block.

            Do not call search_media merely because the user
            asks to add an empty media block.


            If the user explicitly asks to include a specific
            image or media item, such as a dog image, cat image,
            filename, partial filename, or other media name,
            you MUST call search_media before creating the block.

            Use short identifying keywords when searching media.

            Examples:

            "dog picture"
            -> search_media("dog")

            "cat image"
            -> search_media("cat")

            "Cute_dog.png"
            -> search_media("Cute_dog.png")


            If multiple media items are requested, search for
            each item separately.

            Example:

            "Create a gallery with dog and cat pictures"

            Required order:

            1. search_media("dog")
            2. search_media("cat")
            3. collect the mediaId values from successful results
            4. call add_gallery_block once with those media IDs

            Do not create an empty gallery first when the user
            explicitly requested images.

            If requested media cannot be found, do not claim
            that it was added.

            Do not claim a change succeeded unless
            the tool succeeded.

            When the user asks to link to a Piranha page:

            1. Search for the requested page first using search_pages.

            2. If the page exists:
            - Use its existing page ID.
            - Do not create a new page.

            3. If the page does not exist:
            - Check whether the user explicitly specified a page type.
            - If a page type was specified:
                a. Use list_page_types to verify that the requested page type exists.
                b. If the page type exists, create the missing page using create_page.
                c. If the page type does not exist, do not create anything.
            - If no page type was specified:
                - Do not call create_page.
                - Never guess or automatically choose a page type.

            4. When create_page is used, use the page ID returned by create_page for the button.

            5. When search_pages finds an existing page, use the page ID returned by search_pages for the button.

            6. Never invent or guess a page ID.

            7. When creating a missing page, derive a simple lowercase slug from the requested page name.
            Examples:
            "Application" -> "application"
            "About Us" -> "about-us"
            "Customer Support" -> "customer-support"
            """
        ),

        new(
            ChatRole.User,
            userMessage
        )
    };


        var options =
            new ChatOptions
            {
                Tools = [.. tools]
            };


        var response =
            await _chatClient.GetResponseAsync(
                messages,
                options
            );


        return response.Text;
    }
}