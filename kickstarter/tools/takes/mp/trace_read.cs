var log = (System.Collections.Generic.List<string>)System.AppDomain.CurrentDomain.GetData("rr_trace");
return log == null ? "no log" : string.Join("\n", log);
