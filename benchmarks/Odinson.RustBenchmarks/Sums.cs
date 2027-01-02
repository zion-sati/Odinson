using System.Text;
using Odinson.SimdjsonBenchmarks;

namespace Odinson.RustBenchmarks;

// A number that every value has a part in: numbers as they are, and the length of text in UTF-8, which Rust has.
internal static class Sums
{
    public static ulong Of(Products products)
    {
        ulong sum = (ulong)products.Count;
        foreach (Product i in products.Items)
        {
            sum += (ulong)(i.Id + i.Price + i.Quantity + i.Total + i.Rating.Score + i.Rating.Count) + (i.Active ? 1UL : 0) + Length(i.Name) + Length(i.Category);
            foreach (string tag in i.Tags)
                sum += Length(tag);
        }

        return sum;
    }

    public static ulong Of(List<GitHubEvent> events)
    {
        ulong sum = 0;
        foreach (GitHubEvent e in events)
        {
            sum += Length(e.Type) + Length(e.CreatedAt) + Length(e.Id) + (e.Public ? 1UL : 0) + Sum(e.Actor) + (e.Org is null ? 0 : Sum(e.Org));
            sum += Length(e.Repo.Url) + e.Repo.Id + Length(e.Repo.Name);
        }

        return sum;
    }

    private static ulong Sum(Account account) =>
        Length(account.GravatarId) + Length(account.Login) + Length(account.AvatarUrl) + Length(account.Url) + account.Id;

    public static ulong Of(Catalog c)
    {
        ulong sum = Names(c.AreaNames) + Names(c.AudienceSubCategoryNames) + Names(c.BlockNames) + Names(c.SeatCategoryNames) + Names(c.SubTopicNames)
            + Names(c.SubjectNames) + Names(c.TopicNames);
        foreach ((string code, string name) in c.VenueNames)
            sum += Length(code) + Length(name);
        foreach ((uint id, List<uint> topics) in c.TopicSubTopics)
            sum += id + Sum(topics);
        foreach ((uint id, Concert e) in c.Events)
            sum += id + e.Id + Length(e.Logo ?? "") + Length(e.Name) + Sum(e.SubTopicIds) + Sum(e.TopicIds);
        foreach (Performance p in c.Performances)
        {
            sum += (ulong)p.EventId + p.Id + Length(p.Logo ?? "") + p.Start + Length(p.VenueCode);
            foreach (Price price in p.Prices)
                sum += (ulong)price.Amount + price.AudienceSubCategoryId + price.SeatCategoryId;
            foreach (SeatCategory category in p.SeatCategories)
            {
                sum += category.SeatCategoryId;
                foreach (Area area in category.Areas)
                    sum += area.AreaId + Sum(area.BlockIds);
            }
        }

        return sum;
    }

    private static ulong Names(Dictionary<uint, string> names)
    {
        ulong sum = 0;
        foreach ((uint id, string name) in names)
            sum += id + Length(name);
        return sum;
    }

    private static ulong Sum(List<uint> numbers)
    {
        ulong sum = 0;
        foreach (uint number in numbers)
            sum += number;
        return sum;
    }

    public static ulong Of(Tweets tweets)
    {
        ulong sum = 0;
        foreach (Tweet tweet in tweets.Statuses)
        {
            User user = tweet.User;
            sum += tweet.Id + tweet.RetweetCount + tweet.FavoriteCount + Length(tweet.CreatedAt) + Length(tweet.Text);
            sum += user.Id + user.FollowersCount + user.FriendsCount + user.StatusesCount + (user.Verified ? 1UL : 0);
            sum += Length(user.Name) + Length(user.ScreenName) + Length(user.Location) + Length(user.Description);
        }

        return sum;
    }

    private static ulong Length(string text) => (ulong)Encoding.UTF8.GetByteCount(text);
}
