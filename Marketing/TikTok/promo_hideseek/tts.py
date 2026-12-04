import asyncio, json, sys, edge_tts
text = sys.argv[1]; voice = sys.argv[2]; rate = sys.argv[3]; out = sys.argv[4]; pitch = sys.argv[5] if len(sys.argv) > 5 else "+0Hz"
async def main():
    c = edge_tts.Communicate(text, voice, rate=rate, pitch=pitch, boundary="WordBoundary")
    words = []
    with open(out + ".mp3", "wb") as f:
        async for ch in c.stream():
            if ch["type"] == "audio": f.write(ch["data"])
            elif ch["type"] == "WordBoundary":
                words.append({"w": ch["text"], "t": ch["offset"]/1e7, "d": ch["duration"]/1e7})
    json.dump(words, open(out + ".json", "w"), indent=0)
asyncio.run(main())
