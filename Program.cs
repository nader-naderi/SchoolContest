using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.RateLimiting;
using System.Threading.RateLimiting;

var b=WebApplication.CreateBuilder(args);
var dev=b.Environment.IsDevelopment();
b.Services.AddDbContext<SchoolDb>(o=>o.UseNpgsql(b.Configuration.GetConnectionString("School")??throw new InvalidOperationException("Set ConnectionStrings__School")));
var protection=b.Services.AddDataProtection().SetApplicationName("School.v1").PersistKeysToDbContext<SchoolDb>();
if(b.Configuration["KeyCertificate"] is string certificate)
    protection.ProtectKeysWithCertificate(System.Security.Cryptography.X509Certificates.X509CertificateLoader.LoadPkcs12(
        Convert.FromBase64String(certificate), b.Configuration["KeyPassword"],
        System.Security.Cryptography.X509Certificates.X509KeyStorageFlags.EphemeralKeySet));
b.Services.AddIdentity<IdentityUser,IdentityRole>(o=>{
    o.Password.RequiredLength=12;
    o.Lockout.DefaultLockoutTimeSpan=TimeSpan.FromMinutes(10);
}).AddEntityFrameworkStores<SchoolDb>().AddDefaultTokenProviders();
var secure=dev?CookieSecurePolicy.SameAsRequest:CookieSecurePolicy.Always;
b.Services.ConfigureApplicationCookie(o=>{
    o.LoginPath="/Manage/Login"; o.AccessDeniedPath="/denied";
    o.Cookie.SecurePolicy=secure;
    o.ExpireTimeSpan=TimeSpan.FromHours(6);
});
b.Services.Configure<SecurityStampValidatorOptions>(o=>o.ValidationInterval=TimeSpan.FromMinutes(1));
b.Services.AddAntiforgery(o=>{o.HeaderName="X-CSRF";o.Cookie.SecurePolicy=secure;});
b.Services.AddControllersWithViews(o=>o.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()));
b.Services.AddRateLimiter(o=>{
    o.RejectionStatusCode=429;
    o.AddFixedWindowLimiter("login",l=>{l.PermitLimit=40;l.Window=TimeSpan.FromMinutes(1);});
    o.AddFixedWindowLimiter("join",l=>{l.PermitLimit=100;l.Window=TimeSpan.FromSeconds(1);});
});
var app=b.Build();
if(!args.Contains("--design")){
    await using var scope=app.Services.CreateAsyncScope();
    var sp=scope.ServiceProvider;
    await sp.GetRequiredService<SchoolDb>().Database.MigrateAsync();
    var roles=sp.GetRequiredService<RoleManager<IdentityRole>>();
    foreach(var role in new[]{"Owner","Admin","Moderator"})
        if(!await roles.RoleExistsAsync(role)) Check(await roles.CreateAsync(new(role)));
    var users=sp.GetRequiredService<UserManager<IdentityUser>>();
    var login=b.Configuration["Bootstrap:User"];
    if(!(await users.GetUsersInRoleAsync("Owner")).Any()){
        var user=new IdentityUser(login??throw new Exception("Set Bootstrap__User and Bootstrap__Password"));
        Check(await users.CreateAsync(user,b.Configuration["Bootstrap:Password"]??""));
        Check(await users.AddToRoleAsync(user,"Owner"));
    }
}
static void Check(IdentityResult r){
    if(!r.Succeeded)throw new Exception(string.Join(", ",r.Errors.Select(e=>e.Code)));
}
if(!dev){
    app.UseExceptionHandler("/error");
    // Only enable this behind a TLS-only edge with no public access to Kestrel.
    if(b.Configuration.GetValue<bool>("TlsEdge"))
        app.Use(async (ctx,next)=>{ctx.Request.Scheme="https";await next();});
    app.Use(async(ctx,next)=>{
        if(!ctx.Request.IsHttps&&ctx.Request.Path!="/health"){ctx.Response.StatusCode=400;return;}
        await next();
    });
}
app.Use(async(ctx,next)=>{
    var h=ctx.Response.Headers;
    h["Content-Security-Policy"]="default-src 'self'; frame-ancestors 'none'; base-uri 'none'; object-src 'none'; form-action 'self'";
    h["X-Content-Type-Options"]="nosniff";
    h["Referrer-Policy"]="no-referrer";
    h["X-Robots-Tag"]="noindex, nofollow";
    h.CacheControl="no-cache, no-store";
    if(!dev)h["Strict-Transport-Security"]="max-age=31536000";
    await next();
});
app.UseStaticFiles();
app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapGet("/health",async(SchoolDb db)=>await db.Database.CanConnectAsync()?Results.Ok("ready"):Results.StatusCode(503));
app.MapGet("/denied",()=>Results.Text("دسترسی ندارید",statusCode:403));
app.MapMethods("/error",["GET","POST"],()=>Results.Text("خطای موقت سرور",statusCode:500));
app.MapControllerRoute("default","{controller=Play}/{action=Home}/{id?}");
app.Run();
