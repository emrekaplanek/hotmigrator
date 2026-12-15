vcl 4.1;
backend default { .host = "origin"; .port = "80"; }
sub vcl_recv {
 if (req.url !~ "^/[a-f0-9]{64}\.webp$") { return (pass); }
 return (hash);
}
sub vcl_backend_response {
 if (beresp.status != 200) { set beresp.uncacheable = true; return (deliver); }
 set beresp.ttl = 1h;
}
sub vcl_deliver {
 if (obj.hits > 0) { set resp.http.X-Cache = "HIT"; }
 else { set resp.http.X-Cache = "MISS"; }
 set resp.http.X-Edge = server.hostname;
}
