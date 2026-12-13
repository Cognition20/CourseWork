namespace CourseWork.Models;

public record WaitRecord(
    int Order, 
    RequestClass Class, 
    int Urgency, 
    double ArrivalTime, 
    double Wait);