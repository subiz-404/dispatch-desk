using Microsoft.EntityFrameworkCore;
using System.Text.Json.Serialization;
var builder = WebApplication.CreateBuilder(args);
builder.Services.AddDbContext<DeskDb>(o => o.UseSqlite(builder.Configuration.GetConnectionString("Desk") ?? "Data Source=dispatch.db;Default Timeout=5"));
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddEndpointsApiExplorer(); builder.Services.AddSwaggerGen();
var app = builder.Build(); app.UseSwagger(); app.UseSwaggerUI();
using (var scope = app.Services.CreateScope()) {
 var db = scope.ServiceProvider.GetRequiredService<DeskDb>(); db.Database.EnsureCreated();
 if (!db.Drivers.Any()) {
 var now = DateTime.UtcNow;
 db.Drivers.AddRange(new Driver { Id=1, Name="Ali Khan" },new Driver {Id=2,Name="Sara Ahmed"},new Driver {Id=3,Name="Omar Malik",Available=false},new Driver {Id=4,Name="Ayesha Noor"});
 db.Deliveries.AddRange(new Delivery {Id=101,Destination="Gulberg, Lahore",PromisedUtc=now.AddMinutes(-20)},new Delivery {Id=102,Destination="Model Town, Lahore",PromisedUtc=now.AddMinutes(25),Status=Stage.Assigned,DriverId=3,ActiveDriverId=3},new Delivery {Id=103,Destination="DHA, Lahore",PromisedUtc=now.AddHours(2),Status=Stage.InTransit,DriverId=1,ActiveDriverId=1},new Delivery {Id=104,Destination="Johar Town, Lahore",PromisedUtc=now.AddHours(3)});
 db.History.AddRange(new Assignment {DeliveryId=102,DriverId=3,ChangedUtc=now.AddMinutes(-40)},new Assignment {DeliveryId=103,DriverId=1,ChangedUtc=now.AddMinutes(-30)}); db.SaveChanges(); }
}
app.MapGet("/api/desk", async (DeskDb db) => {
 await using var tx = await db.Database.BeginTransactionAsync();
 var deliveries=await db.Deliveries.AsNoTracking().ToListAsync(); var drivers=await db.Drivers.AsNoTracking().ToListAsync(); var now=DateTime.UtcNow;
 return Results.Ok(new {serverUtc=now,drivers,deliveries=deliveries.Select(d=>new {d.Id,d.Destination,PromisedUtc=DateTime.SpecifyKind(d.PromisedUtc,DateTimeKind.Utc),d.Status,d.DriverId,d.Version,late=d.Status!=Stage.Delivered && d.PromisedUtc<=now,atRisk=d.Status!=Stage.Delivered && (d.PromisedUtc<=now.AddMinutes(30) || drivers.Any(x=>x.Id==d.DriverId&&!x.Available)),driverUnavailable=drivers.Any(x=>x.Id==d.DriverId&&!x.Available)}).OrderByDescending(d=>d.late).ThenByDescending(d=>d.atRisk).ThenBy(d=>d.PromisedUtc)});
});
app.MapGet("/api/deliveries/{id:int}/history", async (int id, DeskDb db)=> await db.History.AsNoTracking().Where(h=>h.DeliveryId==id).OrderBy(h=>h.Id).Select(h=>new {h.Id,h.PreviousDriverId,h.DriverId,ChangedUtc=DateTime.SpecifyKind(h.ChangedUtc,DateTimeKind.Utc)}).ToListAsync());
app.MapPut("/api/deliveries/{id:int}/assignment", async (int id, AssignRequest req, DeskDb db)=> await Mutate(db, async ()=> {
 var d=await db.Deliveries.FindAsync(id); if(d is null)return Results.NotFound();
 if(d.Version!=req.Version)return Conflict("Delivery changed. Refresh and retry.");
 var driver=await db.Drivers.FindAsync(req.DriverId); if(driver is null)return Results.BadRequest(new {message="Unknown driver."});
 var busy=await db.Deliveries.AnyAsync(x=>x.ActiveDriverId==req.DriverId&&x.Id!=id);
 var error=Rules.AssignmentError(d.Status,driver.Available,busy); if(error!=null)return Conflict(error);
 if(d.DriverId==driver.Id)return Results.Ok(d);
 db.History.Add(new Assignment {DeliveryId=id,PreviousDriverId=d.DriverId,DriverId=driver.Id,ChangedUtc=DateTime.UtcNow});
 d.DriverId=driver.Id;d.ActiveDriverId=driver.Id;d.Status=Stage.Assigned;d.Version++; await db.SaveChangesAsync();return Results.Ok(d);
}));
app.MapPut("/api/deliveries/{id:int}/status", async (int id, StatusRequest req, DeskDb db)=>await Mutate(db,async()=>{
 var d=await db.Deliveries.FindAsync(id);if(d is null)return Results.NotFound();if(d.Version!=req.Version)return Conflict("Delivery changed. Refresh and retry.");
 var driver=d.DriverId is int driverId?await db.Drivers.FindAsync(driverId):null;
 if(!Rules.CanTransition(d.Status,req.Status,driver?.Available==true))return Conflict("Invalid status transition or unavailable driver.");
 d.Status=req.Status;if(d.Status==Stage.Delivered)d.ActiveDriverId=null;d.Version++;await db.SaveChangesAsync();return Results.Ok(d);
}));
app.MapPut("/api/drivers/{id:int}/availability",async(int id,AvailabilityRequest req,DeskDb db)=>await Mutate(db,async()=>{
 var d=await db.Drivers.FindAsync(id);if(d is null)return Results.NotFound();if(d.Version!=req.Version)return Conflict("Driver changed. Refresh and retry.");d.Available=req.Available;d.Version++;await db.SaveChangesAsync();return Results.Ok(d);
}));
app.Run();
static IResult Conflict(string message)=>Results.Conflict(new {message});
static async Task<IResult> Mutate(DeskDb db,Func<Task<IResult>> action){try{await using var tx=await db.Database.BeginTransactionAsync();var result=await action();await tx.CommitAsync();return result;}catch(DbUpdateException){return Conflict("Concurrent update or driver already booked. Refresh and retry.");}catch(Microsoft.Data.Sqlite.SqliteException e) when(e.SqliteErrorCode is 5 or 6){return Conflict("Database busy. Refresh and retry.");}}
public enum Stage {Pending,Assigned,InTransit,Delivered}
public class Delivery {public int Id{get;set;} public string Destination{get;set;}="";public DateTime PromisedUtc{get;set;} public Stage Status{get;set;} public int? DriverId{get;set;} public int? ActiveDriverId{get;set;} public int Version{get;set;}=1;}
public class Driver {public int Id{get;set;} public string Name{get;set;}="";public bool Available{get;set;}=true;public int Version{get;set;}=1;}
public class Assignment {public int Id{get;set;} public int DeliveryId{get;set;} public int? PreviousDriverId{get;set;} public int DriverId{get;set;} public DateTime ChangedUtc{get;set;}}
public record AssignRequest(int DriverId,int Version);public record StatusRequest(Stage Status,int Version);public record AvailabilityRequest(bool Available,int Version);
public static class Rules {public static string? AssignmentError(Stage stage,bool available,bool busy)=>stage is not (Stage.Pending or Stage.Assigned)?"Driver changes are blocked after dispatch.":!available?"Driver is unavailable.":busy?"Driver already has an active delivery.":null;public static bool CanTransition(Stage from,Stage to,bool available)=>(from==Stage.Assigned&&to==Stage.InTransit&&available)||(from==Stage.InTransit&&to==Stage.Delivered);}
public class DeskDb(DbContextOptions<DeskDb> options):DbContext(options){public DbSet<Delivery> Deliveries=>Set<Delivery>();public DbSet<Driver> Drivers=>Set<Driver>();public DbSet<Assignment> History=>Set<Assignment>();protected override void OnModelCreating(ModelBuilder b){b.Entity<Delivery>().HasIndex(x=>x.ActiveDriverId).IsUnique();b.Entity<Delivery>().Property(x=>x.Version).IsConcurrencyToken();b.Entity<Driver>().Property(x=>x.Version).IsConcurrencyToken();b.Entity<Delivery>().HasOne<Driver>().WithMany().HasForeignKey(x=>x.DriverId);b.Entity<Assignment>().HasOne<Delivery>().WithMany().HasForeignKey(x=>x.DeliveryId);b.Entity<Assignment>().HasOne<Driver>().WithMany().HasForeignKey(x=>x.DriverId);}}
