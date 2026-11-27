using fAInance.Services.Entities;
using fAInance.Services.Models;
using fAInance.Services.Services;
using Microsoft.AspNetCore.Mvc;

namespace fAInance.Web.Controllers;

[ApiController]
[Route("api/categories")]
public class CategoriesController(ICategoryService categories) : ControllerBase
{
    [HttpGet]
    public async Task<IReadOnlyList<Category>> GetAll([FromQuery] TransactionType? type, CancellationToken ct) =>
        await categories.GetAllAsync(type, ct);

    [HttpGet("{id}")]
    public async Task<Category> Get(string id, CancellationToken ct) =>
        await categories.GetByIdAsync(id, ct);

    [HttpPost]
    public async Task<ActionResult<Category>> Create(CategoryInput input, CancellationToken ct)
    {
        var created = await categories.CreateAsync(input, ct);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPut("{id}")]
    public async Task<Category> Update(string id, CategoryInput input, CancellationToken ct) =>
        await categories.UpdateAsync(id, input, ct);

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(string id, CancellationToken ct)
    {
        await categories.DeleteAsync(id, ct);
        return NoContent();
    }
}
