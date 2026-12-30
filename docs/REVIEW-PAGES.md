# Tidehaven review on GitHub Pages

The [street review](../Tools/street-review.html#Explore) uses screenshots from the Mac player. The static export runs independently of Unity. GitHub Pages can host the gallery and split views. The playable game stays in the Mac app.

## Prepare a local preview

Run `node Tools/export-review.mjs` from the project folder on the Mac with the gallery captures. The exporter reads the scene list and checks every image before writing. It uses macOS sips to make full-resolution JPEG copies. The original PNG files remain in place.

Open `Tools/.pages-preview/index.html`. The preview folder is ignored by git. It contains just the HTML, a .nojekyll marker and a captures folder. No saves, logs, source packages or Unity builds are included. A scene link such as `#Explore/ExploreWalk` reopens that view directly.

## Publish only the gallery

For a public release, publish just the contents of the preview folder at the root of a dedicated gh-pages branch. Under **Settings → Pages**, choose **Deploy from a branch**, then select **gh-pages** and **/ (root)**. The expected project URL is `https://jwuthri.github.io/CitySimulator/` with the default domain and project name. The exporter never pushes a branch or changes Pages settings.

See GitHub’s [Pages publishing settings](https://docs.github.com/en/pages/getting-started-with-github-pages/configuring-a-publishing-source-for-your-github-pages-site) for source and visibility controls.
