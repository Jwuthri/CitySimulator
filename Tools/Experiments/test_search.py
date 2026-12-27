import json
import os
import threading
import unittest
from http.server import BaseHTTPRequestHandler, HTTPServer

from citysim import Lab


@unittest.skipUnless(os.getenv("CITYSIM_INTEGRATION"), "set CITYSIM_INTEGRATION=1 for Unity")
class Search(unittest.TestCase):
    def test_local_and_compatible(self):
        lab = Lab()
        city = lab.snapshot("azure")
        before = city.id
        question = "find me all the ingénieurs eating at macdo now"
        local = lab.search(city, question, at="18:00")
        self.assertGreater(local["total"], 0)
        self.assertTrue(all(h["job"] == "Engineer" and not h["traveling"] and
                            h["activity"].startswith("Eating at McDonald") for h in local["results"]))
        stores = lab.search(city, "macdo", at="18:00", limit=1)
        self.assertGreater(stores["total"], 1)
        self.assertEqual(len(stores["results"]), 1)
        for at in ("24:00", "18:60", ""):
            with self.assertRaises(ValueError):
                lab.search(city, question, at=at)

        calls = []

        class Endpoint(BaseHTTPRequestHandler):
            def do_POST(self):
                body = json.loads(self.rfile.read(int(self.headers["Content-Length"])))
                calls.append((self.path, self.headers.get("Authorization"), body))
                self.send_response(200)
                self.send_header("Content-Type", "application/json")
                self.end_headers()
                self.wfile.write(b'{"choices":[{"message":{"content":"SEARCH: resident engineer eating at macdo"}}]}')

        with HTTPServer(("127.0.0.1", 0), Endpoint) as server:
            thread = threading.Thread(target=server.serve_forever, daemon=True)
            thread.start()
            try:
                result = lab.search(city, question, at="18:00", provider="custom", model="test",
                                    api_key="session-example", base_url=f"http://127.0.0.1:{server.server_port}/v1")
            finally:
                server.shutdown()
                thread.join()
        self.assertEqual(result["results"], local["results"])
        self.assertEqual(city.id, before)
        self.assertEqual(len(calls), 1)
        path, auth, body = calls[0]
        self.assertEqual((path, auth, body["model"]), ("/v1/chat/completions", "Bearer session-example", "test"))
        self.assertNotIn("session-example", json.dumps([body, result, city.data]))


if __name__ == "__main__":
    unittest.main()
