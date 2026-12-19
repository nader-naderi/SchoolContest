using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

public class SchoolDb(DbContextOptions<SchoolDb> options) : IdentityDbContext<IdentityUser>(options), IDataProtectionKeyContext
{
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();
    public DbSet<Contest> Contests => Set<Contest>();
    public DbSet<Edition> Editions => Set<Edition>();
    public DbSet<Seat> Seats => Set<Seat>();
    public DbSet<Run> Runs => Set<Run>();
    public DbSet<Log> Logs => Set<Log>();
    public DbSet<Grant> Grants => Set<Grant>();
    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);
        b.Entity<Contest>().HasIndex(x=>x.Slug).IsUnique();
        b.Entity<Grant>().HasKey(x=>new{x.ContestId,x.UserId});
        b.Entity<Seat>().HasIndex(x=>new{x.ContestId,x.Key}).IsUnique();
        b.Entity<Run>().HasIndex(x=>new{x.ContestId,x.Created});
        b.Entity<Run>().HasIndex(x=>new{x.SeatId,x.Number}).IsUnique();
        b.Entity<Run>().HasOne<Edition>().WithMany().HasForeignKey(x=>x.EditionId);
        b.Entity<Run>().HasOne<Seat>().WithMany().HasForeignKey(x=>x.SeatId);
    }
}
public class Contest
{
    public int Id {get;set;}
    public string Slug {get;set;}="";
    public string Title {get;set;}="";
    public string Draft {get;set;}="";
    public int? Live {get;set;}
    public bool Open {get;set;}
    [ConcurrencyCheck] public int Revision {get;set;}
}
public class Grant
{
    public int ContestId {get;set;}
    public string UserId {get;set;}="";
}
public class Log
{
    public long Id {get;set;}
    public DateTime At {get;set;}=DateTime.UtcNow;
    public string Actor {get;set;}="";
    public string Event {get;set;}="";
    public int ContestId {get;set;}
}
public class Edition
{
    public int Id {get;set;}
    public int ContestId {get;set;}
    public string Snapshot {get;set;}="";
    public DateTime Published {get;set;}=DateTime.UtcNow;
}
public class Rules
{
    [Required,StringLength(100)] public string Title {get;set;}="مسابقه دانش‌آموزی";
    [Required,StringLength(80)] public string School {get;set;}="مدرسه من";
    [StringLength(1000)] public string? Intro {get;set;}="برای هر سؤال یک گزینه را انتخاب کنید. پس از ثبت پاسخ امکان تغییر آن وجود ندارد.";
    [Range(3,600)] public int Seconds {get;set;}=20;
    [Range(1,100)] public int Points {get;set;}=1;
    [Range(0,100)] public int Penalty {get;set;}
    [Range(0,100)] public int TimeoutPenalty {get;set;}
    [Range(1,10)] public int Attempts {get;set;}=1;
    [Range(0,60)] public int Feedback {get;set;}=3;
    public bool Shuffle {get;set;}
    public bool Mix {get;set;}
    public bool Reveal {get;set;}=true;
    public bool Results {get;set;}=true;
    public bool Codes {get;set;}
    public bool AskClass {get;set;}=true;
    public bool AskSchool {get;set;}
    [RegularExpression("blue|plum|green")] public string Theme {get;set;}="blue";
    public DateTime? Starts {get;set;}
    public DateTime? Ends {get;set;}
    public List<Question> Items {get;set;}=[];
    public static Rules Read(string json)=>JsonSerializer.Deserialize<Rules>(json)!;
    public string Write()=>JsonSerializer.Serialize(this);
    public bool Available=> !(Clock.Tehran < Starts || Clock.Tehran >= Ends);
}
public static class Clock
{
    public static DateTime Tehran=>Local(DateTime.UtcNow);
    public static DateTime Local(DateTime utc)=>TimeZoneInfo.ConvertTimeFromUtc(utc,TimeZoneInfo.FindSystemTimeZoneById("Asia/Tehran"));
}
public class Question
{
    [Required,StringLength(1200)] public string Text {get;set;}="";
    public string[] Options {get;set;}=["","","",""];
    [Range(1,4)] public int Correct {get;set;}=1;
    [Range(3,600)] public int? Seconds {get;set;}
    [StringLength(1200)] public string? Note {get;set;}
    public bool Valid()=>Validator.TryValidateObject(this,new(this),null,true) && Options.Length==4 &&
        Options.All(o=>!string.IsNullOrWhiteSpace(o)&&o.Length<=500) && Options.Select(o=>o.Trim()).Distinct().Count()==4;
}
public class Seat
{
    public int Id {get;set;}
    public int ContestId {get;set;}
    public string Key {get;set;}="";
    public int Used {get;set;}
    public int Bonus {get;set;}
}
public record Step(int Index,int[] Order);
public record Mark(int Index,int? Choice,int Points,int Millis);
public class Run
{
    public Guid Id {get;set;}=Guid.NewGuid();
    public int ContestId {get;set;}
    public int EditionId {get;set;}
    public int SeatId {get;set;}
    public int Number {get;set;}
    public string Owner {get;set;}="";
    public string Name {get;set;}="";
    public string Grade {get;set;}="";
    public string School {get;set;}="";
    public DateTime Created {get;set;}=DateTime.UtcNow;
    public DateTime? Finished {get;set;}
    public DateTime? Started {get;set;}
    public string Plan {get;set;}="";
    public string Answers {get;set;}="[]";
    public int Score {get;set;}
    public bool Void {get;set;}
    public List<Mark> Marks()=>JsonSerializer.Deserialize<List<Mark>>(Answers)!;
}
