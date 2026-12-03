using LearnHub.Domain.Common;
using LearnHub.Domain.Entities;
using LearnHub.Domain.Interfaces;
using LearnHub.Domain.Queries;
using LearnHub.Domain.ReadModels;

using Microsoft.EntityFrameworkCore;

namespace LearnHub.Infrastructure.Persistence.Repositories;

public sealed class CourseRepository(AppDbContext db) : ICourseRepository
{
    public async Task<PagedResult<CourseSummary>> SearchAsync(CourseFilter filter, CancellationToken ct = default)
    {
        var query = ApplyFilter(db.Courses.AsNoTracking(), filter);
        var total = await query.CountAsync(ct);

        query = (filter.SortBy, filter.Descending) switch
        {
            (CourseSortField.CreatedAt, false) => query.OrderBy(c => c.CreatedAt).ThenBy(c => c.Id),
            (CourseSortField.CreatedAt, true) => query.OrderByDescending(c => c.CreatedAt).ThenBy(c => c.Id),
            (CourseSortField.Students, false) => query.OrderBy(c => c.Enrollments.Count).ThenBy(c => c.Id),
            (CourseSortField.Students, true) => query.OrderByDescending(c => c.Enrollments.Count).ThenBy(c => c.Id),
            (_, true) => query.OrderByDescending(c => c.Title).ThenBy(c => c.Id),
            _ => query.OrderBy(c => c.Title).ThenBy(c => c.Id),
        };

        // Проєкція: викладач і лічильники рахуються в тому ж SQL (JOIN + підзапити),
        // тому кількість запитів не залежить від розміру сторінки (немає N+1).
        var items = await query
            .Skip((filter.Page - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .Select(c => new CourseSummary(
                c.Id,
                c.Title,
                c.Category,
                c.IsPublished,
                c.TeacherId,
                c.Teacher!.FullName,
                c.Lessons.Count,
                c.Enrollments.Count,
                c.CreatedAt))
            .ToListAsync(ct);

        return new PagedResult<CourseSummary>(items, filter.Page, filter.PageSize, total);
    }

    public Task<Course?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        db.Courses.FirstOrDefaultAsync(c => c.Id == id, ct);

    public Task<Course?> GetWithLessonsAsync(Guid id, CancellationToken ct = default) =>
        db.Courses
            .Include(c => c.Teacher)
            .Include(c => c.Lessons)
            .FirstOrDefaultAsync(c => c.Id == id, ct);

    public Task<bool> ExistsAsync(Guid id, CancellationToken ct = default) =>
        db.Courses.AnyAsync(c => c.Id == id, ct);

    public async Task AddAsync(Course course, CancellationToken ct = default) =>
        await db.Courses.AddAsync(course, ct);

    public void Remove(Course course) => db.Courses.Remove(course);

    public Task SaveChangesAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);

    private static IQueryable<Course> ApplyFilter(IQueryable<Course> query, CourseFilter f)
    {
        if (f.DraftsOf is null)
        {
            query = query.Where(c => c.IsPublished);
        }
        else if (f.DraftsOf != CourseFilter.AllDrafts)
        {
            var ownerId = f.DraftsOf.Value;
            query = query.Where(c => c.IsPublished || c.TeacherId == ownerId);
        }

        if (f.Search is not null)
        {
            // Значення передається параметром (без SQL-ін'єкції), а % і _ екрануються,
            // щоб користувацький текст не працював як шаблон LIKE.
            var escaped = f.Search.Replace(@"\", @"\\", StringComparison.Ordinal)
                .Replace("%", @"\%", StringComparison.Ordinal)
                .Replace("_", @"\_", StringComparison.Ordinal);
            var pattern = $"%{escaped}%";
            query = query.Where(c => EF.Functions.ILike(c.Title, pattern, @"\"));
        }

        if (f.Category is not null)
        {
            var category = f.Category.ToLowerInvariant();
            query = query.Where(c => c.Category == category);
        }

        if (f.TeacherId is not null)
        {
            query = query.Where(c => c.TeacherId == f.TeacherId);
        }

        if (f.IsPublished is not null)
        {
            query = query.Where(c => c.IsPublished == f.IsPublished);
        }

        return query;
    }
}
