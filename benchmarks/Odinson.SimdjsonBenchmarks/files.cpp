// The C++ side of the second half of compare-with-simdjson.sh: the four files of compare-with-rust.sh into the types that the
// C# and Rust programs there have, with both of simdjson's ways to read, and the same objects written.
#include "tweets.h"
#include <charconv>
#include <chrono>
#include <cstdio>
#include <cstring>
#include <limits>
#include <map>
#include <mimalloc-new-delete.h>
#include <optional>
#include <stdexcept>

struct Rating {
  int32_t score, count;
};

struct Product {
  int32_t id;
  std::string name, category;
  int32_t price, quantity;
  bool active;
  std::vector<std::string> tags;
  Rating rating;
  int64_t total;
};

struct Products {
  std::vector<Product> items;
  int32_t count;
};

struct Account {
  std::string gravatar_id, login, avatar_url, url;
  uint32_t id;
};

struct Repository {
  std::string url;
  uint32_t id;
  std::string name;
};

struct Event {
  std::string type, created_at;
  Account actor;
  Repository repo;
  bool is_public;
  std::optional<Account> org;
  std::string id;
};

using Events = std::vector<Event>;
using Text = std::optional<std::string>;
using Ids = std::vector<uint32_t>;
using Names = std::map<uint32_t, std::string>;

struct Concert {
  Text description;
  uint32_t id;
  Text logo;
  std::string name;
  Ids sub_topic_ids;
  Text subject_code, subtitle;
  Ids topic_ids;
};

struct Price {
  uint32_t amount, audience_sub_category_id, seat_category_id;
};

struct Area {
  uint32_t area_id;
  Ids block_ids;
};

struct SeatCategory {
  std::vector<Area> areas;
  uint32_t seat_category_id;
};

struct Performance {
  uint32_t event_id, id;
  Text logo, name;
  std::vector<Price> prices;
  std::vector<SeatCategory> seat_categories;
  Text seat_map_image;
  uint64_t start;
  std::string venue_code;
};

struct Catalog {
  Names area_names, audience_sub_category_names, block_names;
  std::map<uint32_t, Concert> events;
  std::vector<Performance> performances;
  Names seat_category_names, sub_topic_names, subject_names, topic_names;
  std::map<uint32_t, Ids> topic_sub_topics;
  std::map<std::string, std::string> venue_names;
};

// A checked document keeps the members in their order. Looked for from the last one on, as on demand, and not from the first
// one, which is what the object's own operator does, the next member is found at once.
class CheckedObject {
  dom::object object;
  dom::object::iterator next, end;

public:
  CheckedObject(dom::element value) : object(value), next(object.begin()), end(object.end()) {}

  simdjson_result<dom::element> operator[](std::string_view name) {
    for (auto at = next; at != end; ++at) {
      if (at.key_equals(name)) {
        dom::element value = at.value();
        next = ++at;
        return value;
      }
    }
    return object[name];
  }
};

template <class Value> struct Kinds;

template <> struct Kinds<dom::element> {
  using Object = CheckedObject;
  using Member = dom::key_value_pair;
  using Members = dom::object;
  using Array = dom::array;
  static std::string_view key(dom::key_value_pair member) { return member.key; }
  static dom::element value(dom::key_value_pair member) { return member.value; }
};

template <> struct Kinds<ondemand::value> {
  using Object = ondemand::object;
  using Member = ondemand::field;
  using Members = ondemand::object;
  using Array = ondemand::array;
  static std::string_view key(ondemand::field &member) { return member.unescaped_key(); }
  static ondemand::value value(ondemand::field &member) { return member.value(); }
};

// Reads the types from a checked document or on demand.
template <class Value> struct Reader {
  using Kind = Kinds<Value>;
  using Object = typename Kind::Object;

  template <class T> static void take(simdjson_result<Value> value, T &result) { read(value.value(), result); }
  template <class T> static void take(Value value, T &result) { read(value, result); }

  static void read(Value value, std::string &result) { result = text(value); }
  static void read(Value value, bool &result) { result = bool(value); }
  static void read(Value value, uint64_t &result) { result = uint64_t(value); }
  static void read(Value value, int64_t &result) { result = int64_t(value); }

  // The libraries for C# and Rust refuse a number that doesn't fit, too.
  static void read(Value value, uint32_t &result) {
    uint64_t number = uint64_t(value);
    if (number > std::numeric_limits<uint32_t>::max()) throw std::out_of_range("uint32_t");
    result = uint32_t(number);
  }

  static void read(Value value, int32_t &result) {
    int64_t number = int64_t(value);
    if (number != int32_t(number)) throw std::out_of_range("int32_t");
    result = int32_t(number);
  }

  static void read(Value value, Rating &result) {
    Object rating(value);
    take(rating["score"], result.score);
    take(rating["count"], result.count);
  }

  static void read(Value value, Account &result) {
    Object account(value);
    take(account["gravatar_id"], result.gravatar_id);
    take(account["login"], result.login);
    take(account["avatar_url"], result.avatar_url);
    take(account["url"], result.url);
    take(account["id"], result.id);
  }

  static void read(Value value, Repository &result) {
    Object repository(value);
    take(repository["url"], result.url);
    take(repository["id"], result.id);
    take(repository["name"], result.name);
  }

  static void read(Value value, Price &result) {
    Object price(value);
    take(price["amount"], result.amount);
    take(price["audienceSubCategoryId"], result.audience_sub_category_id);
    take(price["seatCategoryId"], result.seat_category_id);
  }

  static void read(Value value, Area &result) {
    Object area(value);
    take(area["areaId"], result.area_id);
    take(area["blockIds"], result.block_ids);
  }

  static void read(Value value, SeatCategory &result) {
    Object category(value);
    take(category["areas"], result.areas);
    take(category["seatCategoryId"], result.seat_category_id);
  }

  static void read(Value value, Product &result) {
    Object product(value);
    take(product["id"], result.id);
    take(product["name"], result.name);
    take(product["category"], result.category);
    take(product["price"], result.price);
    take(product["quantity"], result.quantity);
    take(product["active"], result.active);
    take(product["tags"], result.tags);
    take(product["rating"], result.rating);
    take(product["total"], result.total);
  }

  // An event may have no organization. Looking for it would go through the whole event twice on demand, so the members are taken
  // as they come.
  static void read(Value value, Event &result) {
    typename Kind::Members members(value);
    for (typename Kind::Member member : members) {
      std::string_view key = Kind::key(member);
      if (key == "type") read(Kind::value(member), result.type);
      else if (key == "created_at") read(Kind::value(member), result.created_at);
      else if (key == "actor") read(Kind::value(member), result.actor);
      else if (key == "repo") read(Kind::value(member), result.repo);
      else if (key == "public") read(Kind::value(member), result.is_public);
      else if (key == "org") read(Kind::value(member), result.org);
      else if (key == "id") read(Kind::value(member), result.id);
    }
  }

  static void read(Value value, Concert &result) {
    Object concert(value);
    take(concert["description"], result.description);
    take(concert["id"], result.id);
    take(concert["logo"], result.logo);
    take(concert["name"], result.name);
    take(concert["subTopicIds"], result.sub_topic_ids);
    take(concert["subjectCode"], result.subject_code);
    take(concert["subtitle"], result.subtitle);
    take(concert["topicIds"], result.topic_ids);
  }

  static void read(Value value, Performance &result) {
    Object performance(value);
    take(performance["eventId"], result.event_id);
    take(performance["id"], result.id);
    take(performance["logo"], result.logo);
    take(performance["name"], result.name);
    take(performance["prices"], result.prices);
    take(performance["seatCategories"], result.seat_categories);
    take(performance["seatMapImage"], result.seat_map_image);
    take(performance["start"], result.start);
    take(performance["venueCode"], result.venue_code);
  }

  static void read(Value value, User &result) {
    Object user(value);
    take(user["id"], result.id);
    take(user["name"], result.name);
    take(user["screen_name"], result.screen_name);
    take(user["location"], result.location);
    take(user["description"], result.description);
    take(user["followers_count"], result.followers_count);
    take(user["friends_count"], result.friends_count);
    take(user["verified"], result.verified);
    take(user["statuses_count"], result.statuses_count);
  }

  static void read(Value value, Tweet &result) {
    Object tweet(value);
    take(tweet["created_at"], result.created_at);
    take(tweet["id"], result.id);
    take(tweet["text"], result.text);
    take(tweet["user"], result.user);
    take(tweet["retweet_count"], result.retweet_count);
    take(tweet["favorite_count"], result.favorite_count);
  }

  template <class T> static void read(Value value, std::optional<T> &result) {
    if (!value.is_null()) read(value, result.emplace());
  }

  template <class T> static void read(Value value, std::vector<T> &result) {
    typename Kind::Array array(value);
    for (auto element : array) take(element, result.emplace_back());
  }

  static void read_key(std::string_view key, std::string &result) { result = key; }

  static void read_key(std::string_view key, uint32_t &result) {
    auto [end, error] = std::from_chars(key.data(), key.data() + key.size(), result);
    if (error != std::errc() || end != key.data() + key.size()) throw std::invalid_argument("key");
  }

  // The names come in order, so each one belongs at the end. A name that comes again replaces the first.
  template <class Id, class T> static void read(Value value, std::map<Id, T> &result) {
    typename Kind::Members members(value);
    for (typename Kind::Member member : members) {
      Id id;
      read_key(Kind::key(member), id);
      T item{};
      read(Kind::value(member), item);
      result.insert_or_assign(result.end(), std::move(id), std::move(item));
    }
  }
};

template <class Value, class Document> static void read_document(Document &document, Tweets &result) {
  Reader<Value>::take(document["statuses"], result);
}

template <class Value, class Document> static void read_document(Document &document, Products &result) {
  Reader<Value>::take(document["items"], result.items);
  Reader<Value>::take(document["count"], result.count);
}

template <class Value> static void read_document(dom::element &document, Events &result) { Reader<dom::element>::read(document, result); }

template <class Value> static void read_document(ondemand::document &document, Events &result) {
  for (auto event : document) Reader<ondemand::value>::take(event, result.emplace_back());
}

template <class Value, class Document> static void read_document(Document &document, Catalog &result) {
  Reader<Value>::take(document["areaNames"], result.area_names);
  Reader<Value>::take(document["audienceSubCategoryNames"], result.audience_sub_category_names);
  Reader<Value>::take(document["blockNames"], result.block_names);
  Reader<Value>::take(document["events"], result.events);
  Reader<Value>::take(document["performances"], result.performances);
  Reader<Value>::take(document["seatCategoryNames"], result.seat_category_names);
  Reader<Value>::take(document["subTopicNames"], result.sub_topic_names);
  Reader<Value>::take(document["subjectNames"], result.subject_names);
  Reader<Value>::take(document["topicNames"], result.topic_names);
  Reader<Value>::take(document["topicSubTopics"], result.topic_sub_topics);
  Reader<Value>::take(document["venueNames"], result.venue_names);
}

using Json = builder::string_builder;

template <constevalutil::fixed_string name> static void put_name(Json &json) {
  json.escape_and_append_with_quotes<name>();
  json.append_colon();
}

static void put(Json &json, const std::string &value) { json.escape_and_append_with_quotes(std::string_view(value)); }
static void put(Json &json, bool value) { json.append(value); }
static void put(Json &json, int32_t value) { json.append(value); }
static void put(Json &json, uint32_t value) { json.append(value); }
static void put(Json &json, int64_t value) { json.append(value); }
static void put(Json &json, uint64_t value) { json.append(value); }
static void put(Json &json, const Ids &value) { json.append(value); }
static void put(Json &json, const std::vector<std::string> &value) { json.append(value); }
template <class T> static void put(Json &json, const std::optional<T> &value);
template <class T> static void put(Json &json, const std::vector<T> &value);
template <class Id, class T> static void put(Json &json, const std::map<Id, T> &value);

template <constevalutil::fixed_string name, class T> static void put_first(Json &json, const T &value) {
  json.start_object();
  put_name<name>(json);
  put(json, value);
}

template <constevalutil::fixed_string name, class T> static void put_next(Json &json, const T &value) {
  json.append_comma();
  put_name<name>(json);
  put(json, value);
}

static void put(Json &json, const Rating &value) {
  put_first<"score">(json, value.score);
  put_next<"count">(json, value.count);
  json.end_object();
}

static void put(Json &json, const Product &value) {
  put_first<"id">(json, value.id);
  put_next<"name">(json, value.name);
  put_next<"category">(json, value.category);
  put_next<"price">(json, value.price);
  put_next<"quantity">(json, value.quantity);
  put_next<"active">(json, value.active);
  put_next<"tags">(json, value.tags);
  put_next<"rating">(json, value.rating);
  put_next<"total">(json, value.total);
  json.end_object();
}

static void put(Json &json, const Products &value) {
  put_first<"items">(json, value.items);
  put_next<"count">(json, value.count);
  json.end_object();
}

static void put(Json &json, const Account &value) {
  put_first<"gravatar_id">(json, value.gravatar_id);
  put_next<"login">(json, value.login);
  put_next<"avatar_url">(json, value.avatar_url);
  put_next<"url">(json, value.url);
  put_next<"id">(json, value.id);
  json.end_object();
}

static void put(Json &json, const Repository &value) {
  put_first<"url">(json, value.url);
  put_next<"id">(json, value.id);
  put_next<"name">(json, value.name);
  json.end_object();
}

static void put(Json &json, const Event &value) {
  put_first<"type">(json, value.type);
  put_next<"created_at">(json, value.created_at);
  put_next<"actor">(json, value.actor);
  put_next<"repo">(json, value.repo);
  put_next<"public">(json, value.is_public);
  put_next<"org">(json, value.org);
  put_next<"id">(json, value.id);
  json.end_object();
}

static void put(Json &json, const Price &value) {
  put_first<"amount">(json, value.amount);
  put_next<"audienceSubCategoryId">(json, value.audience_sub_category_id);
  put_next<"seatCategoryId">(json, value.seat_category_id);
  json.end_object();
}

static void put(Json &json, const Area &value) {
  put_first<"areaId">(json, value.area_id);
  put_next<"blockIds">(json, value.block_ids);
  json.end_object();
}

static void put(Json &json, const SeatCategory &value) {
  put_first<"areas">(json, value.areas);
  put_next<"seatCategoryId">(json, value.seat_category_id);
  json.end_object();
}

static void put(Json &json, const Concert &value) {
  put_first<"description">(json, value.description);
  put_next<"id">(json, value.id);
  put_next<"logo">(json, value.logo);
  put_next<"name">(json, value.name);
  put_next<"subTopicIds">(json, value.sub_topic_ids);
  put_next<"subjectCode">(json, value.subject_code);
  put_next<"subtitle">(json, value.subtitle);
  put_next<"topicIds">(json, value.topic_ids);
  json.end_object();
}

static void put(Json &json, const Performance &value) {
  put_first<"eventId">(json, value.event_id);
  put_next<"id">(json, value.id);
  put_next<"logo">(json, value.logo);
  put_next<"name">(json, value.name);
  put_next<"prices">(json, value.prices);
  put_next<"seatCategories">(json, value.seat_categories);
  put_next<"seatMapImage">(json, value.seat_map_image);
  put_next<"start">(json, value.start);
  put_next<"venueCode">(json, value.venue_code);
  json.end_object();
}

static void put(Json &json, const Catalog &value) {
  put_first<"areaNames">(json, value.area_names);
  put_next<"audienceSubCategoryNames">(json, value.audience_sub_category_names);
  put_next<"blockNames">(json, value.block_names);
  put_next<"events">(json, value.events);
  put_next<"performances">(json, value.performances);
  put_next<"seatCategoryNames">(json, value.seat_category_names);
  put_next<"subTopicNames">(json, value.sub_topic_names);
  put_next<"subjectNames">(json, value.subject_names);
  put_next<"topicNames">(json, value.topic_names);
  put_next<"topicSubTopics">(json, value.topic_sub_topics);
  put_next<"venueNames">(json, value.venue_names);
  json.end_object();
}

template <class T> static void put(Json &json, const std::optional<T> &value) {
  if (value) put(json, *value);
  else json.append_null();
}

template <class T> static void put(Json &json, const std::vector<T> &value) {
  json.start_array();
  for (const T &element : value) {
    if (&element != value.data()) json.append_comma();
    put(json, element);
  }
  json.end_array();
}

static void put_key(Json &json, const std::string &key) { put(json, key); }

static void put_key(Json &json, uint32_t key) {
  json.append('"');
  json.append(key);
  json.append('"');
}

template <class Id, class T> static void put(Json &json, const std::map<Id, T> &value) {
  json.start_object();
  bool first = true;
  for (const auto &[key, item] : value) {
    if (!first) json.append_comma();
    first = false;
    put_key(json, key);
    json.append_colon();
    put(json, item);
  }
  json.end_object();
}

static std::string_view write_document(Json &json, const Tweets &tweets) { return write(json, tweets); }

template <class T> static std::string_view write_document(Json &json, const T &value) {
  put(json, value);
  return json.view();
}

static uint64_t sum_of(const Tweets &tweets) { return sum(tweets); }

static uint64_t sum_of(const Products &products) {
  uint64_t sum = products.count;
  for (const Product &i : products.items) {
    sum += i.id + i.price + i.quantity + i.total + i.rating.score + i.rating.count + i.active + i.name.size() + i.category.size();
    for (const std::string &tag : i.tags) sum += tag.size();
  }
  return sum;
}

static uint64_t sum_of(const Account &a) { return a.gravatar_id.size() + a.login.size() + a.avatar_url.size() + a.url.size() + a.id; }

static uint64_t sum_of(const Events &events) {
  uint64_t sum = 0;
  for (const Event &e : events) {
    sum += e.type.size() + e.created_at.size() + e.id.size() + e.is_public + sum_of(e.actor) + (e.org ? sum_of(*e.org) : 0);
    sum += e.repo.url.size() + e.repo.id + e.repo.name.size();
  }
  return sum;
}

static uint64_t sum_of(const Ids &ids) {
  uint64_t sum = 0;
  for (uint32_t id : ids) sum += id;
  return sum;
}

static uint64_t sum_of(const Names &names) {
  uint64_t sum = 0;
  for (const auto &[id, name] : names) sum += id + name.size();
  return sum;
}

static uint64_t sum_of(const Catalog &c) {
  uint64_t sum = sum_of(c.area_names) + sum_of(c.audience_sub_category_names) + sum_of(c.block_names) +
                 sum_of(c.seat_category_names) + sum_of(c.sub_topic_names) + sum_of(c.subject_names) + sum_of(c.topic_names);
  for (const auto &[code, name] : c.venue_names) sum += code.size() + name.size();
  for (const auto &[id, topics] : c.topic_sub_topics) sum += id + sum_of(topics);
  for (const auto &[id, e] : c.events)
    sum += uint64_t(id) + e.id + (e.logo ? e.logo->size() : 0) + e.name.size() + sum_of(e.sub_topic_ids) + sum_of(e.topic_ids);
  for (const Performance &p : c.performances) {
    sum += uint64_t(p.event_id) + p.id + (p.logo ? p.logo->size() : 0) + p.start + p.venue_code.size();
    for (const Price &price : p.prices) sum += uint64_t(price.amount) + price.audience_sub_category_id + price.seat_category_id;
    for (const SeatCategory &category : p.seat_categories) {
      sum += category.seat_category_id;
      for (const Area &area : category.areas) sum += area.area_id + sum_of(area.block_ids);
    }
  }
  return sum;
}

// Makes the compiler believe that someone looks at the value, so that it can't leave out what made it.
template <class T> static void keep(const T &value) { asm volatile("" : : "r"(&value) : "memory"); }

// The mean of two seconds of work, as in the C# and Rust programs.
template <class Run> static void measure(const std::string &name, int runs, uint64_t sum, size_t bytes, Run run) {
  for (int i = 0; i < runs; i++) run();
  using Time = std::chrono::duration<double, std::micro>;
  auto start = std::chrono::steady_clock::now();
  size_t total = 0;
  Time time{};
  do {
    for (int i = 0; i < runs; i++) run();
    total += runs;
    time = std::chrono::steady_clock::now() - start;
  } while (time < std::chrono::seconds(2));
  printf("%s %.2f us, %zu bytes, sum %llu\n", name.c_str(), time.count() / total, bytes, static_cast<unsigned long long>(sum));
}

template <class T> static T read_checked(dom::parser &parser, const padded_string &json) {
  T result{};
  dom::element document = parser.parse(json);
  read_document<dom::element>(document, result);
  return result;
}

template <class T> static T read_on_demand(ondemand::parser &parser, const padded_string &json) {
  T result{};
  ondemand::document document = parser.iterate(json);
  read_document<ondemand::value>(document, result);
  return result;
}

template <class T> static void race(const std::string &file, int runs, const padded_string &json) {
  dom::parser parser;
  ondemand::parser on_demand;
  T value = read_checked<T>(parser, json);
  measure("simdjson " + file + " read", runs, sum_of(value), json.size(), [&] { keep(read_checked<T>(parser, json)); });
  measure("simdjson-on-demand " + file + " read", runs, sum_of(read_on_demand<T>(on_demand, json)), json.size(),
          [&] { keep(read_on_demand<T>(on_demand, json)); });
  Json builder;
  padded_string written(write_document(builder, value));
  measure("simdjson " + file + " write", runs, sum_of(read_checked<T>(parser, written)), written.size(), [&] {
    Json json;
    keep(write_document(json, value));
  });
}

int main(int count, char **arguments) {
  if (count != 3) {
    fprintf(stderr, "Usage: files <twitter, products, github_events or citm_catalog> <file>\n");
    return 1;
  }
  std::string file = arguments[1];
  padded_string json = padded_string::load(arguments[2]);
  if (file == "twitter") race<Tweets>(file, 20, json);
  else if (file == "products") race<Products>(file, 1000, json);
  else if (file == "github_events") race<Events>(file, 200, json);
  else race<Catalog>(file, 20, json);
}
