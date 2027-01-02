// The C++ side of compare-with-simdjson.sh: the same members into the same objects, with both of simdjson's ways to read, and
// the same objects written.
#include "tweets.h"
#include <algorithm>
#include <chrono>
#include <cstdio>
#include <cstring>
#include <mimalloc-new-delete.h>

template <class Run> static double measure(Run run) {
  constexpr int rounds = 60, runs_per_round = 20;
  volatile size_t used = 0;
  for (int i = 0; i < rounds * runs_per_round; i++) used = used + run();
  double best = 1e99;
  for (int round = 0; round < rounds; round++) {
    auto start = std::chrono::steady_clock::now();
    for (int i = 0; i < runs_per_round; i++) used = used + run();
    std::chrono::duration<double, std::micro> time = std::chrono::steady_clock::now() - start;
    best = std::min(best, time.count() / runs_per_round);
  }
  return best;
}

static void print(const char *name, double time, const Tweets &tweets) {
  printf("%s %.1f us, sum %llu\n", name, time, static_cast<unsigned long long>(sum(tweets)));
}

int main(int count, char **arguments) {
  if (count != 3) {
    fprintf(stderr, "Usage: simdjson <checked, on-demand or write> <file>\n");
    return 1;
  }
  padded_string json = padded_string::load(arguments[2]);
  dom::parser parser;
  if (!strcmp(arguments[1], "checked")) {
    print("simdjson", measure([&] { return read_checked(parser, json).size(); }), read_checked(parser, json));
  } else if (!strcmp(arguments[1], "on-demand")) {
    ondemand::parser on_demand;
    print("simdjson-on-demand", measure([&] { return read_on_demand(on_demand, json).size(); }), read_on_demand(on_demand, json));
  } else {
    Tweets tweets = read_checked(parser, json);
    double time = measure([&] {
      builder::string_builder result;
      return write(result, tweets).size();
    });
    builder::string_builder result;
    padded_string written(write(result, tweets));
    print(("simdjson writing " + std::to_string(written.size()) + " bytes in").c_str(), time, read_checked(parser, written));
  }
}
