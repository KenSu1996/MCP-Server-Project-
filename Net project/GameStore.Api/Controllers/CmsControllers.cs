using Microsoft.AspNetCore.Mvc;
using Piranha;

using GameStore.Api.Models;

namespace GameStore.Api.Controllers;

public class CmsController : Controller
{
    private readonly IApi _api;

    public CmsController(IApi api)
    {
        _api = api;
    }

    [Route("/simplepage")]
    public async Task<IActionResult> SimplePage(Guid id)
    {
        var page =
            await _api.Pages.GetByIdAsync<SimplePage>(id);

        if (page is null)
        {
            return NotFound();
        }

        return View("SimplePage", page);
    }
}