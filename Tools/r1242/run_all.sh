#!/bin/bash
cd /d/others/TapTapGameJam/11days_r123 || exit 1
mkdir -p _r1242verify/final/logs
for s in core new blink reg click special routes r1242; do
  echo "=== section $s $(date +%H:%M:%S) ===" >> _r1242verify/final_run_all.log
  python Tools/r1242/final_run.py "$s" >> _r1242verify/final_run_all.log 2>&1
done
echo "=== ALL DONE $(date +%H:%M:%S) ===" >> _r1242verify/final_run_all.log
