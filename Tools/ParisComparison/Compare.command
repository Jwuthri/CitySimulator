#!/bin/bash
set -eu
cd "$(dirname "$0")"
exec ./build.sh --play
