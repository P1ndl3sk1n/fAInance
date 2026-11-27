using fAInance.Services.Models;
using fAInance.Services.Services;
using Microsoft.AspNetCore.Mvc;

namespace fAInance.Web.Controllers;

[ApiController]
[Route("api/transactions")]
public class TransactionsController(ITransactionService transactions) : ControllerBase
{
    /// <summary>GET api/transactions?year=2026&amp;month=11&amp;type=Expense&amp;categoryId=...&amp;limit=10</summary>
    [HttpGet]
    public async Task<IReadOnlyList<TransactionView>> GetAll([FromQuery] TransactionFilter filter, CancellationToken ct) =>
        await transactions.GetAsync(filter, ct);

    [HttpGet("{id}")]
    public async Task<TransactionView> Get(string id, CancellationToken ct) =>
        await transactions.GetByIdAsync(id, ct);

    /// <summary>GET api/transactions/summary?year=2026&amp;month=11 (defaults to the current month)</summary>
    [HttpGet("summary")]
    public async Task<MonthlySummary> Summary([FromQuery] int? year, [FromQuery] int? month, CancellationToken ct)
    {
        var today = DateTime.Today;
        return await transactions.GetMonthlySummaryAsync(year ?? today.Year, month ?? today.Month, ct);
    }

    [HttpPost]
    public async Task<ActionResult<TransactionView>> Create(TransactionInput input, CancellationToken ct)
    {
        var created = await transactions.CreateAsync(input, ct);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPut("{id}")]
    public async Task<TransactionView> Update(string id, TransactionInput input, CancellationToken ct) =>
        await transactions.UpdateAsync(id, input, ct);

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(string id, CancellationToken ct)
    {
        await transactions.DeleteAsync(id, ct);
        return NoContent();
    }
}
