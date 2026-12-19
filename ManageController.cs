using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualBasic.FileIO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

[Authorize(Roles="Owner,Admin,Moderator")]
public class ManageController(SchoolDb db,UserManager<IdentityUser> users,SignInManager<IdentityUser> sign):Controller
{
    bool Admin=>User.IsInRole("Admin")||User.IsInRole("Owner");
    string Uid=>users.GetUserId(User)!;
    IQueryable<Contest> Allowed()=>Admin?db.Contests:db.Contests.Where(c=>db.Grants.Any(g=>g.ContestId==c.Id&&g.UserId==Uid));
    async Task Audit(string message,int id=0){
        db.Logs.Add(new(){Actor=User.Identity!.Name!,Event=message,ContestId=id});
        await db.SaveChangesAsync();
    }
    IActionResult Back(int id,string message="ذخیره شد"){
        TempData["Message"]=message;
        return RedirectToAction("Edit",new{id});
    }
    [HttpGet,AllowAnonymous] public IActionResult Login()=>View();
    [HttpPost,AllowAnonymous,EnableRateLimiting("login")]
    public async Task<IActionResult> Login(string username,string password){
        if(!string.IsNullOrEmpty(username)&&!string.IsNullOrEmpty(password)&&
            (await sign.PasswordSignInAsync(username,password,false,true)).Succeeded)return RedirectToAction("Index");
        ViewBag.Error="ورود ناموفق بود. اطلاعات را بررسی کنید یا بعداً تلاش کنید.";
        return View();
    }
    [HttpPost] public async Task<IActionResult> Logout(){await sign.SignOutAsync();return Redirect("/");}
    [HttpGet] public async Task<IActionResult> Index(){
        ViewBag.Admin=Admin;
        return View(await Allowed().OrderByDescending(c=>c.Id).ToListAsync());
    }
    [HttpPost,Authorize(Roles="Owner,Admin")]
    public async Task<IActionResult> Create(string title,string slug){
        if(string.IsNullOrWhiteSpace(title)||title.Length>100||!System.Text.RegularExpressions.Regex.IsMatch(slug??"",@"\A[a-z0-9-]{2,50}\z")||
            await db.Contests.AnyAsync(x=>x.Slug==slug))return BadRequest("عنوان یا شناسه نامعتبر یا تکراری است");
        var c=new Contest{Title=title,Slug=slug!,Draft=new Rules{Title=title}.Write()};
        db.Contests.Add(c);
        await Audit("ایجاد "+slug);
        return Back(c.Id);
    }
    [HttpGet] public async Task<IActionResult> Edit(int id){
        var c=await Allowed().SingleOrDefaultAsync(x=>x.Id==id);
        if(c==null)return NotFound();
        ViewBag.Admin=Admin;ViewBag.C=c;
        if(Admin){
            ViewBag.Mods=await users.GetUsersInRoleAsync("Moderator");
            ViewBag.Grants=await db.Grants.Where(g=>g.ContestId==id).Select(g=>g.UserId).ToListAsync();
        }
        return View(Rules.Read(c.Draft));
    }
    [HttpPost] public async Task<IActionResult> Update(int id,int revision,string op,int index=-1){
        var c=await Allowed().SingleOrDefaultAsync(x=>x.Id==id);
        if(c==null)return NotFound();
        if(c.Revision!=revision)return Back(id,"صفحه قدیمی است. تغییرات ثبت نشد.");
        var r=Rules.Read(c.Draft);
        var list=r.Items;
        if(op=="settings"){
            if(!await TryUpdateModelAsync(r,"",x=>x.Title,x=>x.School,x=>x.Intro,x=>x.Seconds,x=>x.Points,x=>x.Penalty,
                x=>x.TimeoutPenalty,x=>x.Attempts,x=>x.Feedback,x=>x.Shuffle,x=>x.Mix,x=>x.Reveal,x=>x.Results,
                x=>x.Codes,x=>x.AskClass,x=>x.AskSchool,x=>x.Theme,x=>x.Starts,x=>x.Ends)||r.Starts>=r.Ends)
                return Back(id,"تنظیمات نامعتبر است. زمان و محدوده اعداد را بررسی کنید.");
            c.Title=r.Title;
        }else if(op=="question"){
            var q=new Question();
            if(!await TryUpdateModelAsync(q,"")||!q.Valid()||index>=list.Count||index< -1)return Back(id,"چهار گزینه متفاوت و یک پاسخ درست لازم است.");
            if(index<0)list.Add(q);else list[index]=q;
        }else if(op=="delete"&&index>=0&&index<list.Count)list.RemoveAt(index);
        else if(op=="import"){
            try{
                var csv=Request.Form["csv"].ToString();
                if(csv.Length>500000)return BadRequest();
                using var parser=new TextFieldParser(new StringReader(csv.TrimStart('\uFEFF')));
                parser.SetDelimiters(",");
                if(parser.ReadFields() is not {Length:8} header||header[0]!="Question")return Back(id,"از قالب نمونه استفاده کنید.");
                var batch=new List<Question>();
                while(!parser.EndOfData){
                    var a=parser.ReadFields()!;
                    if(a.Length!=8||!int.TryParse(a[5],out var correct))throw new FormatException();
                    var q=new Question{Text=a[0],Options=a[1..5],Correct=correct,Seconds=a[6]==""?null:int.Parse(a[6]),Note=a[7]};
                    if(!q.Valid())throw new FormatException();
                    batch.Add(q);
                }
                if(batch.Count==0||list.Count+batch.Count>200)throw new FormatException();
                if(Request.Form["confirm"]!="yes"){
                    ViewBag.C=c;ViewBag.Csv=csv;
                    return View("Preview",batch);
                }
                list.AddRange(batch);
            }catch(Exception ex) when(ex is FormatException or OverflowException or MalformedLineException){
                return Back(id,"فایل نامعتبر است. ستون‌ها، زمان و گزینه‌ها را بررسی کنید. حداکثر ۲۰۰ سؤال.");
            }
        }else if(Admin&&op=="publish"&&list.Count>0){
            await using var tx=await db.Database.BeginTransactionAsync();
            var e=new Edition{ContestId=id,Snapshot=c.Draft};
            db.Editions.Add(e);await db.SaveChangesAsync();
            c.Live=e.Id;c.Open=true;c.Revision++;
            await Audit("انتشار نسخه "+e.Id,id);
            await tx.CommitAsync();
            return Back(id,"منتشر شد");
        }else if(Admin&&op=="toggle"&&c.Live!=null)c.Open=!c.Open;
        else return BadRequest();
        if(list.Count>200)return Back(id,"حداکثر ۲۰۰ سؤال");
        c.Draft=r.Write();c.Revision++;
        await Audit(op,id);
        return Back(id);
    }
    [HttpPost,Authorize(Roles="Owner,Admin")]
    public async Task<IActionResult> Codes(int id,int count){
        if(count<1||count>3000||!await db.Contests.AnyAsync(c=>c.Id==id))return BadRequest();
        var codes=new List<string>{"Code"};
        for(int i=0;i<count;i++){
            string code="K"+Convert.ToHexString(RandomNumberGenerator.GetBytes(7));
            db.Seats.Add(new(){ContestId=id,Key=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(code)))});
            codes.Add(code);
        }
        await Audit("تولید کد "+count,id);
        return File(Encoding.UTF8.GetBytes(string.Join("\r\n",codes)),"text/csv","codes-"+id+".csv");
    }
    [HttpPost,Authorize(Roles="Owner,Admin")]
    public async Task<IActionResult> Grant(int id,string uid){
        var u=await users.FindByIdAsync(uid);
        if(u==null||!await users.IsInRoleAsync(u,"Moderator")||!await db.Contests.AnyAsync(x=>x.Id==id))return BadRequest();
        var g=await db.Grants.FindAsync(id,uid);
        if(g==null)db.Grants.Add(new(){ContestId=id,UserId=uid});else db.Grants.Remove(g);
        await Audit((g==null?"افزودن ":"حذف ")+u.UserName,id);
        return Back(id);
    }
    [HttpGet,Authorize(Roles="Owner,Admin")]
    public async Task<IActionResult> Staff(){
        var rows=new List<(IdentityUser User,string Role)>();
        foreach(var u in await users.Users.ToListAsync())rows.Add((u,(await users.GetRolesAsync(u)).FirstOrDefault()??""));
        ViewBag.Logs=await db.Logs.OrderByDescending(x=>x.Id).Take(100).ToListAsync();
        return View(rows);
    }
    [HttpPost,Authorize(Roles="Owner,Admin")]
    public async Task<IActionResult> Staff(string username,string role,string? password,string? uid){
        if(uid!=null){
            var target=await users.FindByIdAsync(uid);
            if(target==null||await users.IsInRoleAsync(target,"Owner")||!User.IsInRole("Owner")&&!await users.IsInRoleAsync(target,"Moderator"))return Forbid();
            await users.SetLockoutEndDateAsync(target,await users.IsLockedOutAsync(target)?null:DateTimeOffset.UtcNow.AddYears(10));
            await users.UpdateSecurityStampAsync(target);
            await Audit("تغییر وضعیت "+target.UserName);
        }else{
            if(role!="Moderator"&&!(role=="Admin"&&User.IsInRole("Owner")))return Forbid();
            await using var tx=await db.Database.BeginTransactionAsync();
            var user=new IdentityUser(username);
            var result=await users.CreateAsync(user,password??"");
            if(!result.Succeeded){TempData["Message"]=string.Join(" ",result.Errors.Select(x=>x.Description));return RedirectToAction("Staff");}
            if(!(await users.AddToRoleAsync(user,role)).Succeeded)return BadRequest();
            await Audit("ایجاد کاربر "+username);
            await tx.CommitAsync();
        }
        return RedirectToAction("Staff");
    }
    [HttpPost] public async Task<IActionResult> Password(string current,string password){
        var u=(await users.GetUserAsync(User))!;
        var result=await users.ChangePasswordAsync(u,current,password);
        if(result.Succeeded){await sign.RefreshSignInAsync(u);await Audit("تغییر گذرواژه");}
        TempData["Message"]=result.Succeeded?"گذرواژه تغییر کرد":"گذرواژه فعلی یا جدید معتبر نیست";
        return RedirectToAction("Index");
    }
    [HttpPost,Authorize(Roles="Owner,Admin")]
    public async Task<IActionResult> Reset(Guid id){
        await using var tx=await db.Database.BeginTransactionAsync();
        var run=await db.Runs.FromSqlInterpolated($"SELECT * FROM \"Runs\" WHERE \"Id\"={id} FOR UPDATE").SingleOrDefaultAsync();
        if(run==null||run.Void)return BadRequest();
        run.Void=true;
        await db.Seats.Where(x=>x.Id==run.SeatId).ExecuteUpdateAsync(s=>s.SetProperty(x=>x.Bonus,x=>x.Bonus+1));
        await Audit("ابطال و اعطای فرصت "+id,run.ContestId);
        await tx.CommitAsync();
        return RedirectToAction("Report",new{id=run.ContestId});
    }
    [HttpGet] public async Task<IActionResult> Report(int id,bool export=false,string? grade=null,int? version=null){
        var c=await Allowed().SingleOrDefaultAsync(x=>x.Id==id);
        if(c==null)return NotFound();
        var query=db.Runs.AsNoTracking().Where(x=>x.ContestId==id);
        ViewBag.Grades=await query.Select(x=>x.Grade).Distinct().ToListAsync();
        ViewBag.Grade=grade;ViewBag.Version=version;
        if(!string.IsNullOrEmpty(grade))query=query.Where(x=>x.Grade==grade);
        if(version!=null)query=query.Where(x=>x.EditionId==version);
        var runs=await query.OrderByDescending(x=>x.Score).ThenBy(x=>x.Created).ToListAsync();
        var versions=(await db.Editions.Where(x=>x.ContestId==id).ToListAsync()).ToDictionary(x=>x.Id,x=>Rules.Read(x.Snapshot));
        ViewBag.Versions=versions;ViewBag.C=c;ViewBag.Admin=Admin;
        if(!export)return View(runs);
        if(!Admin)return Forbid();
        var sb=new StringBuilder("\uFEFFRun,Name,Class,School,Version,Attempt,StartedTehran,Status,Score,Question,Choice,Correct,Milliseconds,Points\r\n");
        static string Quote(string s)=>"\"'"+s.Replace("\"","\"\"")+"\"";
        foreach(var a in runs){
            string row=$"{a.Id},{Quote(a.Name)},{Quote(a.Grade)},{Quote(a.School)},{a.EditionId},{a.Number},{Clock.Local(a.Created):yyyy-MM-dd HH:mm:ss},{(a.Void?"void":a.Finished==null?"incomplete":"done")},{a.Score}";
            if(a.Answers=="[]")sb.Append(row+",,,,,\r\n");
            foreach(var m in a.Marks())sb.Append($"{row},{m.Index+1},{m.Choice},{versions[a.EditionId].Items[m.Index].Correct},{m.Millis},{m.Points}\r\n");
        }
        await Audit("خروجی نتایج",id);
        return File(Encoding.UTF8.GetBytes(sb.ToString()),"text/csv","results-"+id+".csv");
    }
}
