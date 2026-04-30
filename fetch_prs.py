import urllib.request
import json

url = "https://api.github.com/repos/NetchX/Netch/pulls?state=all&per_page=50"
req = urllib.request.Request(url, headers={'User-Agent': 'Mozilla/5.0'})
try:
    with urllib.request.urlopen(req) as response:
        data = json.loads(response.read().decode())
        for pr in data:
            if 'dependabot' not in pr['user']['login']:
                print(f"#{pr['number']}: {pr['title']} ({pr['state']}) - {pr['html_url']}")
except Exception as e:
    print(e)
