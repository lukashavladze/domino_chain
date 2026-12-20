using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Firebase;
using Firebase.Auth;
using Firebase.Firestore;
using UnityEngine;

internal static class RankingService
{
    const string Key="DominoChain.PublicNickname";
    public static string Name => PlayerPrefs.GetString(Key,"");
    static Task<string> session;
    static Task pending=Task.CompletedTask;
    static string published;
    public sealed class Table
    {
        public List<(string name,int level,bool mine)> rows=new();
        public long rank;
        public int level;
    }

    public static void SetName(string value)
    {
        PlayerPrefs.SetString(Key,value);
        PlayerPrefs.Save();
    }

    static async Task<string> Login()
    {
#if UNITY_EDITOR
        if (!System.IO.File.Exists(System.IO.Path.Combine(Application.dataPath,"google-services.json")))
            throw new InvalidOperationException("setup");
#endif
        if(await DominoAnalytics.Dependencies()!=DependencyStatus.Available)
            throw new InvalidOperationException("dependencies");
        var auth=FirebaseAuth.DefaultInstance;
        var user=auth.CurrentUser;
        if (user==null)
        {
            user=(await auth.SignInAnonymouslyAsync()).User;
            if (user!=null) DominoAnalytics.Registered();
        }
        return user.UserId;
    }

    static Task<string> LoginOnce()
    {
        if(session==null || session.IsCanceled || session.IsFaulted) session=Login();
        return session;
    }

    static CollectionReference Players => FirebaseFirestore.DefaultInstance.Collection("dominoRankings");
    static async Task Publish(Task previous,string name,int level)
    {
        try { await previous; } catch(Exception) { /* Retry with latest checkpoint. */ }
        string id=await LoginOnce();
        string key=id+":"+name+":"+level;
        if(published==key) return;
        await Players.Document(id).SetAsync(new Dictionary<string,object>{{"name",name},{"level",level}});
        published=key;
    }

    public static async void Checkpoint(int level)
    {
        if(Name.Length==0 || !Application.isPlaying) return;
        try { await (pending=Publish(pending,Name,level)); }
        catch(Exception) { /* Local progress remains authoritative. Retry on next sync. */ }
    }

    public static async Task<Table> Read()
    {
        var query=Fetch();
        if(await Task.WhenAny(query,Task.Delay(12000))!=query)
        {
            _=Observe(query);
            throw new TimeoutException();
        }
        return await query;
    }

    static async Task Observe(Task query)
    {
        try { await query; } catch(Exception) { }
    }

    static async Task<Table> Fetch()
    {
        int level=TreasureWallet.Load().Level;
        await (pending=Publish(pending,Name,level));
        string id=await LoginOnce();
        var top=Players.OrderByDescending("level").Limit(20).GetSnapshotAsync(Source.Server);
        var higher=Players.WhereGreaterThan("level",level).Count.GetSnapshotAsync(AggregateSource.Server);
        await Task.WhenAll(top,higher);
        var table=new Table {level=level,rank=1+Convert.ToInt64(higher.Result.Count)};
        foreach(var doc in top.Result.Documents)
            table.rows.Add((doc.GetValue<string>("name"),doc.GetValue<int>("level"),doc.Id==id));
        return table;
    }
}
