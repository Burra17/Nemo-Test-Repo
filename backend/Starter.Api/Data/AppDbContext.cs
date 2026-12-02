using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Starter.Api.Domain;
using Starter.Api.Features.Todos;

namespace Starter.Api.Data;

/// <summary>Todos and teams as before, plus Identity's tables for users and roles.</summary>
public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : IdentityDbContext<AppUser>(options)
{
    public DbSet<Todo> Todos => Set<Todo>();

    public DbSet<Team> Teams => Set<Team>();

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Identity's own tables (AspNetUsers, AspNetRoles, ...) are configured by the base class.
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Team>(team =>
        {
            team.HasKey(t => t.Id);
            team.Property(t => t.Name).HasMaxLength(100).IsRequired();
            team.Property(t => t.Slug).HasMaxLength(50).IsRequired();
            team.HasIndex(t => t.Slug).IsUnique();
            team.Property(t => t.InviteCode).HasMaxLength(50).IsRequired();
            team.HasIndex(t => t.InviteCode).IsUnique();
        });

        modelBuilder.Entity<AppUser>(user =>
        {
            user.HasOne(u => u.Team).WithMany().HasForeignKey(u => u.TeamId).OnDelete(DeleteBehavior.Restrict);
            user.HasIndex(u => u.TeamId);
        });

        modelBuilder.Entity<Todo>(todo =>
        {
            todo.HasKey(t => t.Id);
            todo.Property(t => t.Title).HasMaxLength(TodoRules.MaxTitleLength).IsRequired();
            todo.HasIndex(t => t.TeamId);
        });

        modelBuilder.Entity<RefreshToken>(token =>
        {
            token.HasKey(t => t.Id);
            token.Property(t => t.TokenHash).HasMaxLength(64).IsRequired(); // SHA-256 as hex
            token.HasIndex(t => t.TokenHash).IsUnique();
            token.HasIndex(t => t.FamilyId);
            token.HasOne(t => t.User).WithMany().HasForeignKey(t => t.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        TeamSeed.Apply(modelBuilder);
    }
}
