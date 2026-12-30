#!/bin/bash
# Put this worktree's HEAD on master in the main checkout, where other people
# have unsaved edits. Files nobody touched are replaced. Files with unsaved
# edits get both changes, and the edits stay unsaved. Any conflict stops the
# script before it changes anything.
set -euo pipefail
new=$(git rev-parse HEAD)
main=$(git worktree list --porcelain | sed -n '1s/^worktree //p')
g(){ git -C "$main" "$@"; }
stop(){ echo "Nothing landed. $1" >&2; exit 1; }
[[ -z $(git status --porcelain --untracked-files=no) ]] || stop "Commit your work first."
[[ $(g branch --show-current) == master ]] || stop "The main checkout is not on master."
base=$(g rev-parse HEAD)
[[ $base != "$new" ]] || stop "master is already here."
git merge-base --is-ancestor "$base" "$new" || stop "Merge master into this worktree and test again."
g diff --cached --quiet || stop "Someone has staged changes in the main checkout."
stage=$(mktemp -d)
trap 'rm -rf -- "$stage"' EXIT
count=0; paths=(); kinds=(); conflicts=()
while IFS= read -r -d '' kind && IFS= read -r -d '' path; do
    work="$main/$path"; out="$stage/$count"
    if [[ $kind == A ]]; then
        git cat-file --filters "$new:$path" >"$out.new"
        if [[ -e $work ]]; then cmp -s "$work" "$out.new" || { conflicts+=("$path"); continue; }; fi
    elif g diff --quiet HEAD -- "$path"; then
        [[ $kind == D ]] || git cat-file --filters "$new:$path" >"$out.new"
    elif [[ $kind == D || ! -e $work ]]; then conflicts+=("$path"); continue
    else
        cp "$work" "$out.work"
        git cat-file --filters "$base:$path" >"$out.base"
        git cat-file --filters "$new:$path" >"$out.theirs"
        git merge-file -p "$out.work" "$out.base" "$out.theirs" >"$out.new" 2>/dev/null || { conflicts+=("$path"); continue; }
        echo "Kept unsaved edits in $path"
    fi
    paths+=("$path"); kinds+=("$kind"); count=$((count+1))
done < <(git diff --name-status --no-renames -z "$base" "$new")
[[ ${#conflicts[@]} == 0 ]] || stop "Unsaved edits overlap in: ${conflicts[*]}"
for ((i=0;i<count;i++)); do
    [[ ! -e $stage/$i.work ]] || cmp -s "$stage/$i.work" "$main/${paths[i]}" || stop "${paths[i]} changed just now. Run this again."
done
g update-ref refs/heads/master "$new" "$base"
for ((i=0;i<count;i++)); do
    work="$main/${paths[i]}"
    if [[ ${kinds[i]} == D ]]; then rm -f -- "$work"; continue; fi
    mkdir -p "$(dirname "$work")"
    [[ $(git ls-tree "$new" -- "${paths[i]}") != 100755* ]] || chmod +x "$stage/$i.new"
    [[ -x $stage/$i.new ]] || chmod 644 "$stage/$i.new"
    cp -p "$stage/$i.new" "$work.landing" && mv -f "$work.landing" "$work"
done
g reset -q
echo "master is at $(git log -1 --format='%h %s') · $count files"
