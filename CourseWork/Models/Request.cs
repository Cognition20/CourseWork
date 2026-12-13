namespace CourseWork.Models;

public sealed class Request
{
    public int Id { get; init; }
    public RequestClass Class { get; init; }
    public int Urgency { get; init; }        
    public double ArrivalTime { get; init; }  
    public double ServiceTime { get; set; }
    public double WarrantyDeadline  { get; init; }
}




