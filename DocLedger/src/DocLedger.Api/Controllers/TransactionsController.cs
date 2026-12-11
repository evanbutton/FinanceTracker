using DocLedger.Api.Auth;
using DocLedger.Core.Interfaces;
using DocLedger.Core.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DocLedger.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/transactions")]
public class TransactionsController(IDocumentService service) : ControllerBase
{
    /// <summary>One month of transactions (the latest if none is given), plus the months available.</summary>
    [HttpGet]
    public async Task<ActionResult<TransactionMonth>> Get([FromQuery] string? month, CancellationToken ct) =>
        Ok(await service.GetTransactionsAsync(User.GetUserId(), month, ct));
}
