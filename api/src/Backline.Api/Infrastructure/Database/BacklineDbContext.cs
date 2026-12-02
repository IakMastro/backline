using Microsoft.EntityFrameworkCore;

namespace Backline.Api.Infrastructure.Database;

// EX-02 stub: registering it in Program.cs (Part A) and adding DbSets and configuration (Part B) are yours.
public sealed class BacklineDbContext(DbContextOptions<BacklineDbContext> options) : DbContext(options);
