using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

public class PlayController(SchoolDb db,IWebHostEnvironment env): Controller
{
    const string Cookie="school-player";
    static string Hash(string s)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s)));
    string Owner=>Hash(Request.Cookies[Cookie]??"");
    public IActionResult Home()=>View();

    [HttpGet("/c/{slug}")]
    public async Task<IActionResult> Welcome(string slug){
        var c=await db.Contests.SingleOrDefaultAsync(x=>x.Slug==slug);
        if(c?.Live==null)return NotFound("مسابقه پیدا نشد");
        if(!Request.Cookies.ContainsKey(Cookie))
            Response.Cookies.Append(Cookie,Convert.ToHexString(RandomNumberGenerator.GetBytes(32)),
                new(){HttpOnly=true,Secure=!env.IsDevelopment(),SameSite=SameSiteMode.Lax,MaxAge=TimeSpan.FromDays(7),Path="/"});
        else ViewBag.Resume=await db.Runs.Where(x=>x.ContestId==c.Id&&x.Owner==Owner&&!x.Void&&x.Finished==null)
            .Select(x=>(Guid?)x.Id).FirstOrDefaultAsync();
        ViewBag.Contest=c;
        return View(Rules.Read((await db.Editions.FindAsync(c.Live.Value))!.Snapshot));
    }
    [HttpPost("/c/{slug}"),EnableRateLimiting("join")]
    public async Task<IActionResult> Join(string slug,string name,string? grade,string? school,string? code,int version){
        IActionResult Fail(string message){TempData["Error"]=message;return RedirectToAction("Welcome",new{slug});}
        if(Request.Cookies[Cookie]?.Length!=64||string.IsNullOrWhiteSpace(name)||name.Length>80||grade?.Length>60||school?.Length>80||code?.Length>80)
            return Fail("نام و مشخصات را کامل کنید و کوکی مرورگر را فعال کنید.");
        await using var tx=await db.Database.BeginTransactionAsync();
        var c=await db.Contests.FromSqlInterpolated($"SELECT * FROM \"Contests\" WHERE \"Slug\"={slug} FOR SHARE").SingleOrDefaultAsync();
        if(c==null||!c.Open||c.Live!=version)return Fail("وضعیت مسابقه تغییر کرده است.");
        var r=Rules.Read((await db.Editions.FindAsync(version))!.Snapshot);
        if(!r.Available||r.AskClass&&string.IsNullOrWhiteSpace(grade)||r.AskSchool&&string.IsNullOrWhiteSpace(school))
            return Fail("زمان ورود یا مشخصات را بررسی کنید.");
        string key;
        if(r.Codes)key=Hash((code??"").Trim().ToUpperInvariant());
        else{
            key=Owner;
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO \"Seats\" (\"ContestId\",\"Key\",\"Used\",\"Bonus\") VALUES ({c.Id},{key},0,0) ON CONFLICT DO NOTHING");
        }
        var seat=await db.Seats.FromSqlInterpolated($"SELECT * FROM \"Seats\" WHERE \"ContestId\"={c.Id} AND \"Key\"={key} FOR UPDATE").SingleOrDefaultAsync();
        if(seat==null)return Fail("کد شرکت معتبر نیست.");
        var old=await db.Runs.FirstOrDefaultAsync(x=>x.SeatId==seat.Id&&!x.Void&&x.Finished==null);
        if(old!=null&&old.Owner==Owner)return RedirectToAction("Quiz",new{id=old.Id});
        if(old!=null||seat.Used>=r.Attempts+seat.Bonus)return Fail("این سهمیه قبلاً استفاده شده است.");
        int[] Order(int count,bool shuffle){
            var a=Enumerable.Range(0,count).ToArray();
            if(shuffle)Random.Shared.Shuffle(a);
            return a;
        }
        var plan=Order(r.Items.Count,r.Shuffle).Select(i=>new Step(i,Order(4,r.Mix)));
        var run=new Run{SeatId=seat.Id,Number=++seat.Used,ContestId=c.Id,EditionId=version,
            Owner=Owner,Name=name.Trim(),Grade=r.AskClass?grade!.Trim():"",School=r.AskSchool?school!.Trim():r.School,
            Plan=JsonSerializer.Serialize(plan),Started=DateTime.UtcNow};
        db.Runs.Add(run);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return RedirectToAction("Quiz",new{id=run.Id});
    }

    [HttpGet("/quiz/{id:guid}")]
    public async Task<IActionResult> Quiz(Guid id){
        var run=await db.Runs.FindAsync(id);
        if(run==null||run.Owner!=Owner||run.Void)return NotFound();
        ViewBag.Id=id;
        return View(Rules.Read((await db.Editions.FindAsync(run.EditionId))!.Snapshot));
    }

    [HttpPost("/quiz/{id:guid}/state")]
    public async Task<IActionResult> State(Guid id,string actionName,int position,int? choice){
        var now=DateTime.UtcNow;
        await using var tx=await db.Database.BeginTransactionAsync();
        var run=await db.Runs.FromSqlInterpolated($"SELECT * FROM \"Runs\" WHERE \"Id\"={id} FOR UPDATE").SingleOrDefaultAsync();
        if(run==null||run.Void||run.Owner!=Owner)return NotFound();
        var rules=Rules.Read((await db.Editions.FindAsync(run.EditionId))!.Snapshot);
        var plan=JsonSerializer.Deserialize<Step[]>(run.Plan)!;
        var marks=run.Marks();
        int n=marks.Count;
        if(run.Started==null&&n<plan.Length&&actionName=="next"&&position==n)
            run.Started=DateTime.UtcNow;
        if(run.Started is DateTime start){
            var step=plan[n];
            var q=rules.Items[step.Index];
            int limit=(q.Seconds??rules.Seconds)*1000;
            int elapsed=(int)Math.Clamp((now-start).TotalMilliseconds,0,limit);
            if(elapsed>=limit||actionName=="answer"&&position==n&&choice is >=0 and <4){
                int? selected=elapsed>=limit?null:step.Order[choice!.Value]+1;
                int points=selected==null?-rules.TimeoutPenalty:selected==q.Correct?rules.Points:-rules.Penalty;
                marks.Add(new(step.Index,selected,points,elapsed));
                run.Answers=JsonSerializer.Serialize(marks);
                run.Score+=points;
                run.Started=null;
                if(++n==plan.Length)run.Finished=now;
            }
        }
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        if(n==plan.Length&&actionName=="next"&&position==n){
            if(!rules.Results)return Json(new{mode="done"});
            return Json(new{mode="done",score=run.Score,max=plan.Length*rules.Points,
                correct=marks.Count(m=>m.Choice==rules.Items[m.Index].Correct),
                missed=marks.Count(m=>m.Choice==null),total=n,seconds=marks.Sum(m=>m.Millis)/1000});
        }
        bool feedback=run.Started==null;
        var item=plan[feedback?n-1:n];
        var question=rules.Items[item.Index];
        var duration=question.Seconds??rules.Seconds;
        var last=feedback?marks[^1]:null;
        return Json(new{mode=feedback?"feedback":"question",position=n,total=plan.Length,
            text=question.Text,options=item.Order.Select(i=>question.Options[i]),
            duration,remaining=run.Started is DateTime t?Math.Max(0,(t.AddSeconds(duration)-DateTime.UtcNow).TotalMilliseconds):0,
            delay=rules.Feedback,selected=last?.Choice==null?-1:Array.IndexOf(item.Order,last.Choice.Value-1),
            correct=feedback&&rules.Reveal?Array.IndexOf(item.Order,question.Correct-1):-1,
            status=!feedback||!rules.Reveal?"saved":last?.Choice==null?"timeout":last.Choice==question.Correct?"right":"wrong",
            note=feedback&&rules.Reveal?question.Note:null});
    }
}
