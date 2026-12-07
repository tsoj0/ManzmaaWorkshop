"""Runs a build script inside background Blender and prints its `result` dict as JSON.

usage: blender -b --factory-startup --python run.py -- <build_script.py>
"""
import json, sys

p = sys.argv[sys.argv.index('--') + 1]
ns = {"__file__": p}
exec(compile(open(p).read(), p, 'exec'), ns)
print("RESULT_JSON " + json.dumps(ns['result']))
