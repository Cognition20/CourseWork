namespace CourseWork.Models;

public record Event(
    EventType Type, 
    RequestClass Class, 
    Request? Request);
    
    