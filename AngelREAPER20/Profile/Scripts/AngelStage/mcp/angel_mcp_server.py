"""Compatibility launcher. Does not poll a second command channel."""
import argparse,subprocess,sys
from pathlib import Path
p=argparse.ArgumentParser()
p.add_argument('--resource',type=Path,default=Path(__file__).resolve().parents[3])
args=p.parse_args()
root=args.resource.resolve()
if root!=Path(__file__).resolve().parents[3]:sys.exit('Start the Angel MCP launcher inside the chosen installation.')
folder=root/'Scripts/MarineMCP'
sys.exit(subprocess.call([str(folder/'.venv/Scripts/python.exe'),'-E','-s','-B','-X','utf8',str(folder/'server.py'),'--on-demand','--profile',str(root)]))
