using DocLedger.Api.Auth;
using DocLedger.Api.Dtos;
using DocLedger.Core.Interfaces;
using DocLedger.Core.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DocLedger.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/documents")]
public class DocumentsController(IDocumentService service) : ControllerBase
{
    private const int MaxBytes = 10 * 1024 * 1024;

    [HttpPost]
    [RequestSizeLimit(MaxBytes + 64 * 1024)] // room for the multipart envelope
    public async Task<ActionResult<DocumentResponse>> Upload(
        IFormFile file, [FromForm] DateOnly? documentDate, CancellationToken ct)
    {
        if (file.Length is 0 or > MaxBytes)
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Choose a PDF up to 10 MB.");

        using var buffer = new MemoryStream();
        await file.CopyToAsync(buffer, ct);
        var bytes = buffer.ToArray();

        // Trust the file's contents, not its name or declared content type.
        if (!bytes.AsSpan().StartsWith("%PDF-"u8))
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "That file isn't a PDF.");

        try
        {
            var document = await service.IngestAsync(
                User.GetUserId(), Path.GetFileName(file.FileName), bytes, documentDate, ct);
            return CreatedAtAction(nameof(GetById), new { id = document.Id }, DocumentResponse.From(document));
        }
        catch (DuplicateException ex)
        {
            return Problem(statusCode: StatusCodes.Status409Conflict, title: ex.Message);
        }
        catch (InvalidPdfException ex)
        {
            return Problem(statusCode: StatusCodes.Status422UnprocessableEntity, title: ex.Message);
        }
        catch (ExtractionFailedException ex)
        {
            return Problem(statusCode: StatusCodes.Status502BadGateway, title: ex.Message);
        }
    }

    [HttpGet]
    public async Task<ActionResult<PagedResult<DocumentResponse>>> List(
        [FromQuery] DocumentQuery query, CancellationToken ct)
    {
        var result = await service.GetAsync(User.GetUserId(), query, ct);
        var items = result.Items.Select(DocumentResponse.From).ToList();
        return Ok(new PagedResult<DocumentResponse>(items, result.Page, result.PageSize, result.TotalCount));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<DocumentResponse>> GetById(int id, CancellationToken ct)
    {
        var document = await service.GetByIdAsync(User.GetUserId(), id, ct);
        return document is null ? NotFound() : Ok(DocumentResponse.From(document));
    }

    [HttpPut("{id:int}/date")]
    public async Task<IActionResult> SetDate(int id, SetDateRequest request, CancellationToken ct) =>
        await service.SetDateAsync(User.GetUserId(), id, request.DocumentDate, ct) ? NoContent() : NotFound();

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct) =>
        await service.DeleteAsync(User.GetUserId(), id, ct) ? NoContent() : NotFound();
}
