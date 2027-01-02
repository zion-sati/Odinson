// The tweets that both C++ programs read and write: the members of Tweets.cs.
#pragma once
#include "simdjson.h"
#include <string>
#include <vector>

using namespace simdjson;

struct User {
  uint64_t id;
  std::string name, screen_name, location, description;
  bool verified;
  uint64_t followers_count, friends_count, statuses_count;
};

struct Tweet {
  std::string created_at;
  uint64_t id;
  std::string text;
  User user;
  uint64_t retweet_count, favorite_count;
};

using Tweets = std::vector<Tweet>;

static std::string text(ondemand::value value) { return std::string(std::string_view(value.get_string())); }
static std::string text(dom::element value) { return std::string(std::string_view(value)); }

// The members in the order in which they are in the file, which is the fastest for both.
template <class Object> static Tweet read_tweet(Object &tweet) {
  Tweet result;
  result.created_at = text(tweet["created_at"]);
  result.id = uint64_t(tweet["id"]);
  result.text = text(tweet["text"]);
  Object user = tweet["user"];
  result.user.id = uint64_t(user["id"]);
  result.user.name = text(user["name"]);
  result.user.screen_name = text(user["screen_name"]);
  result.user.location = text(user["location"]);
  result.user.description = text(user["description"]);
  result.user.followers_count = uint64_t(user["followers_count"]);
  result.user.friends_count = uint64_t(user["friends_count"]);
  result.user.verified = bool(user["verified"]);
  result.user.statuses_count = uint64_t(user["statuses_count"]);
  result.retweet_count = uint64_t(tweet["retweet_count"]);
  result.favorite_count = uint64_t(tweet["favorite_count"]);
  return result;
}

static Tweets read_on_demand(ondemand::parser &parser, const padded_string &json) {
  Tweets result;
  ondemand::document document = parser.iterate(json);
  for (ondemand::object tweet : document["statuses"]) result.push_back(read_tweet(tweet));
  return result;
}

static Tweets read_checked(dom::parser &parser, const padded_string &json) {
  Tweets result;
  dom::element document = parser.parse(json);
  for (dom::object tweet : dom::array(document["statuses"])) result.push_back(read_tweet(tweet));
  return result;
}

static uint64_t sum(const Tweets &tweets) {
  uint64_t sum = 0;
  for (const Tweet &tweet : tweets) {
    const User &user = tweet.user;
    sum += tweet.id + tweet.retweet_count + tweet.favorite_count + tweet.created_at.size() + tweet.text.size();
    sum += user.id + user.followers_count + user.friends_count + user.statuses_count + user.verified;
    sum += user.name.size() + user.screen_name.size() + user.location.size() + user.description.size();
  }
  return sum;
}

// The names are known to the compiler, which is the fastest way to write them. A std::string would be copied for the call.
static std::string_view write(builder::string_builder &json, const Tweets &tweets) {
  json.start_object();
  json.escape_and_append_with_quotes<"statuses">();
  json.append_colon();
  json.start_array();
  for (const Tweet &tweet : tweets) {
    if (&tweet != tweets.data()) json.append_comma();
    json.start_object();
    json.append_key_value<"created_at">(std::string_view(tweet.created_at));
    json.append_comma();
    json.append_key_value<"id">(tweet.id);
    json.append_comma();
    json.append_key_value<"text">(std::string_view(tweet.text));
    json.append_comma();
    json.escape_and_append_with_quotes<"user">();
    json.append_colon();
    const User &user = tweet.user;
    json.start_object();
    json.append_key_value<"id">(user.id);
    json.append_comma();
    json.append_key_value<"name">(std::string_view(user.name));
    json.append_comma();
    json.append_key_value<"screen_name">(std::string_view(user.screen_name));
    json.append_comma();
    json.append_key_value<"location">(std::string_view(user.location));
    json.append_comma();
    json.append_key_value<"description">(std::string_view(user.description));
    json.append_comma();
    json.append_key_value<"verified">(user.verified);
    json.append_comma();
    json.append_key_value<"followers_count">(user.followers_count);
    json.append_comma();
    json.append_key_value<"friends_count">(user.friends_count);
    json.append_comma();
    json.append_key_value<"statuses_count">(user.statuses_count);
    json.end_object();
    json.append_comma();
    json.append_key_value<"retweet_count">(tweet.retweet_count);
    json.append_comma();
    json.append_key_value<"favorite_count">(tweet.favorite_count);
    json.end_object();
  }
  json.end_array();
  json.end_object();
  return json.view();
}
