using DocLedger.Api.Auth;
using DocLedger.Api.Dtos;
using DocLedger.Core.Interfaces;
using DocLedger.Core.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DocLedger.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/fields")]
public class FieldsController(IFieldService fields, IDocumentService documents) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IEnumerable<FieldResponse>>> List(CancellationToken ct) =>
        Ok((await fields.GetAsync(User.GetUserId(), ct)).Select(FieldResponse.From));

    [HttpPost]
    public async Task<ActionResult<FieldResponse>> Create(CreateFieldRequest request, CancellationToken ct)
    {
        try
        {
            var field = await fields.CreateAsync(
                User.GetUserId(), request.Name, request.Hint, request.Kind, request.IsAdditive, ct);
            return StatusCode(StatusCodes.Status201Created, FieldResponse.From(field));
        }
        catch (DuplicateException ex)
        {
            return Problem(statusCode: StatusCodes.Status409Conflict, title: ex.Message);
        }
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct) =>
        await fields.DeleteAsync(User.GetUserId(), id, ct) ? NoContent() : NotFound();

    [HttpGet("{id:int}/insights")]
    public async Task<ActionResult<FieldInsights>> Insights(
        int id, [FromQuery] DateOnly? from, [FromQuery] DateOnly? to, CancellationToken ct)
    {
        var result = await documents.GetInsightsAsync(User.GetUserId(), id, from, to, ct);
        return result is null ? NotFound() : Ok(result);
    }
}
