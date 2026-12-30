using System.Security.Claims;

using Expense.Application.Reports;

using Microsoft.AspNetCore.Authorization;

using Microsoft.AspNetCore.Mvc;

using Microsoft.AspNetCore.RateLimiting;

 

namespace Expense.Api.Controllers;

 

[Authorize, ApiController, Route("api/books/me/reports/monthly")]

public sealed class ReportsController(MonthlyReportService reports) : ControllerBase

{

    [HttpGet]

    public async Task<IActionResult> Get([FromQuery] int year, [FromQuery] int month,

        CancellationToken ct)

    {

        var ownerId = Guid.Parse(User.FindFirstValue("sub")!);

        return Ok(await reports.GetAsync(ownerId, year, month, ct));

    }

 

    [HttpPost("advice")]

    [EnableRateLimiting("advice")]

    public async Task<IActionResult> Advice([FromQuery] int year, [FromQuery] int month,

        CancellationToken ct)

    {

        var ownerId = Guid.Parse(User.FindFirstValue("sub")!);

        var text = await reports.GetAdviceAsync(ownerId, year, month, ct);

        return Ok(new { advice = text });

    }

}