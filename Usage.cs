using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;

record AccountLimits(List<Quota> Windows,string Plan,List<string> Credits,List<string> Warnings,List<string> Models);
record Usage(Dictionary<DateOnly,long> Daily,bool Available,long? Lifetime,long? Peak,long? Current,long? Longest,long? Turn){
    public (long? Total,bool Partial) Month(DateOnly today){
        var days=Daily.Where(k=>k.Key<=today&&k.Key>=today.AddDays(1-today.Day)).ToArray();
        decimal total=days.Sum(k=>(decimal)k.Value);
        return (days.Length==0||total>Official.Safe?null:(long)total,days.Length<today.Day);
    }
    public static string Duration(long s)=>s>=3600?$"{s/3600}h {s%3600/60:00}m":s>=60?$"{s/60}m {s%60:00}s":$"{s}s";
}
static partial class Official {
    public const long Safe=9007199254740991;
    static long? Count(JsonElement v)=>v.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined?null:
        v.ValueKind==JsonValueKind.Number&&v.TryGetInt64(out long n)&&n is >=0 and <=Safe?n:throw new FormatException();
    public static Usage ReadUsage(JsonElement response){
        var summary=response.GetProperty("summary");
        var daily=response.GetProperty("dailyUsageBuckets");
        Dictionary<DateOnly,long> days=[];
        if(daily.ValueKind!=JsonValueKind.Null){
            foreach(var row in daily.EnumerateArray()){
                var date=DateOnly.ParseExact(row.GetProperty("startDate").GetString()!,"yyyy-MM-dd",CultureInfo.InvariantCulture);
                days.Add(date,Count(row.GetProperty("tokens"))??throw new FormatException());
            }
        }
        return new(days,daily.ValueKind!=JsonValueKind.Null,Count(summary.GetProperty("lifetimeTokens")),
            Count(summary.Field("peakDailyTokens")),Count(summary.Field("currentStreakDays")),
            Count(summary.Field("longestStreakDays")),Count(summary.Field("longestRunningTurnSec")));
    }
    static AccountLimits Account(JsonElement response,List<(string Id,JsonElement Value)> buckets,List<Quota> windows){
        List<string> credits=[],warnings=[],models=[];
        var plan=response.Field("rateLimits").Field("planType").GetStringOrEmpty().Trim();
        if(response.Field("ordinaryUsageAllowed").ValueKind==JsonValueKind.False)warnings.Add("Ordinary included usage unavailable");
        var resets=response.Field("rateLimitResetCredits");
        if(resets.ValueKind is not (JsonValueKind.Null or JsonValueKind.Undefined)){
            long count=Count(resets.GetProperty("availableCount"))??throw new FormatException();
            if(count>0)credits.Add($"{count:N0} reset credits available");
        }
        foreach(var (id,b) in buckets){
            if(plan.Length==0)plan=b.Field("planType").GetStringOrEmpty().Trim();
            string name=b.Field("limitName").GetStringOrEmpty();
            if(name=="")name=id;
            var model=b.Field("normalModelSlug").GetStringOrEmpty();
            if(model!="")models.Add(name+" · "+model);
            var reached=b.Field("rateLimitReachedType").GetStringOrEmpty();
            if(reached!="")warnings.Add(name+" · "+reached.Replace('_',' '));
            if(b.Field("spendControlReached").ValueKind==JsonValueKind.True)warnings.Add(name+" · Spending limit reached");
            var info=b.Field("credits");
            if(info.Field("unlimited").ValueKind==JsonValueKind.True)credits.Add("Unlimited credits");
            else if(info.Field("balance").ToString() is {Length:>0} balance&&(!double.TryParse(balance,out var n)||n!=0))
                credits.Add("Credits  "+balance);
            var individual=b.Field("individualLimit");
            foreach(string key in new[]{"limit","used","remainingPercent"}){
                var value=individual.Field(key).ToString();
                if(value!="")credits.Add(key=="remainingPercent"?"Individual remaining  "+value+"%":"Individual "+key+"  "+value);
            }
            if(individual.Field("resetsAt") is {ValueKind:JsonValueKind.Number} time)
                credits.Add($"Resets {DateTimeOffset.FromUnixTimeSeconds(time.GetInt64()).LocalDateTime:MMM d HH:mm}");
        }
        return new(windows,CultureInfo.CurrentCulture.TextInfo.ToTitleCase(plan.Replace('_',' ')),credits,warnings,models);
    }
    static string GetStringOrEmpty(this JsonElement field)=>field.ValueKind==JsonValueKind.String?field.GetString()!:"";
}
