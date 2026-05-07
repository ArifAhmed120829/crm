using System;
using System.Collections.Generic;
using System.Linq;

public class Program
{
    public static void Main()
    {
        var list = new[] { new { Name = "Test" } }.ToList();
        var dynamicList = list as List<dynamic>;
        Console.WriteLine("List as List<dynamic> is: " + (dynamicList == null ? "NULL" : "NOT NULL"));
        
        var enumList = list as IEnumerable<dynamic>;
        Console.WriteLine("List as IEnumerable<dynamic> is: " + (enumList == null ? "NULL" : "NOT NULL"));
    }
}
