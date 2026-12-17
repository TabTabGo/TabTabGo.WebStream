using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace TabTabGo.WebStream.TestKit;

/// <summary>The Core unit of work over a test context.</summary>
public class TestUnitOfWork(DbContext context)
    : TabTabGo.Data.EF.UnitOfWork(context, NullLogger<TabTabGo.Data.EF.UnitOfWork>.Instance), TabTabGo.Core.Data.IUnitOfWork
{
}
