import { readFileSync, writeFileSync } from "node:fs";
import { join, dirname } from "node:path";
import { fileURLToPath } from "node:url";

const icons = {
  Home: "house",
  Programs: "app-window",
  Disk: "hard-drive",
  Widget: "picture-in-picture-2",
  Settings: "settings",
  Calm: "circle-check",
  Watch: "circle-exclamation-point",
  High: "triangle-exclamation-point",
  Critical: "octagon-exclamation-point",
  Info: "info",
  Search: "search",
  Lock: "lock",
  Close: "x",
  Check: "check",
  Folder: "folder",
  File: "file",
  Play: "play",
  Grip: "grip-vertical",
  Up: "chevron-up",
  Down: "chevron-down",
  Right: "chevron-right",
  Back: "arrow-left",
  Undo: "rotate-ccw",
  Chart: "chart-line",
  TopLeft: "arrow-up-left",
  TopRight: "arrow-up-right",
  BottomLeft: "arrow-down-left",
  BottomRight: "arrow-down-right",
  Palette: "palette",
  Trash: "trash",
  StepBack: "undo-2",
  StepForward: "redo-2",
  Plus: "plus",
  Copy: "copy",
  Picture: "image",
  Shape: "shapes",
  Export: "upload",
  Import: "download",
  Processor: "cpu",
  Board: "circuit-board",
  Memory: "memory-stick",
  Graphics: "gpu",
  Screen: "monitor",
  Battery: "battery-medium",
  Windows: "grid-2x2",
  Star: "star",
  Heart: "heart",
  Bolt: "zap",
  Game: "gamepad-2",
  Work: "briefcase",
  Music: "headphones",
  Network: "arrow-down-up",
  Clock: "clock",
  Received: "arrow-down",
  Sent: "arrow-up",
  Tidy: "layout-dashboard",
  Brush: "paintbrush",
  Ask: "message-circle-question-mark",
  Spark: "sparkles",
  Outside: "external-link",
  Refresh: "refresh-cw",
  Start: "rocket",
  Grown: "trending-up",
  Shield: "shield-check",
  Speed: "gauge",
  Unplug: "unplug",
  Enlarge: "maximize-2",
  Reduce: "minimize-2",
};

const number = (value) => Number(value ?? 0);
const round = (value) => +value.toFixed(3);

const shapes = {
  path: (a) =>
    a.d.replace(/^m\s*(-?[\d.]+)[\s,]*(-?[\d.]+)(?=\s*[-\d.])/, "M$1 $2l").replace(/^m/, "M"),
  line: (a) => `M${a.x1} ${a.y1}L${a.x2} ${a.y2}`,
  polyline: (a) => `M${a.points.trim().split(/\s+/).join("L")}`,
  polygon: (a) => `M${a.points.trim().split(/\s+/).join("L")}Z`,
  circle: (a) => ellipse(number(a.cx), number(a.cy), number(a.r), number(a.r)),
  ellipse: (a) => ellipse(number(a.cx), number(a.cy), number(a.rx), number(a.ry)),
  rect: (a) => {
    const [x, y, w, h] = [a.x, a.y, a.width, a.height].map(number);
    const r = number(a.rx ?? a.ry);
    const arc = (dx, dy) => (r ? `a${r} ${r} 0 0 1 ${dx} ${dy}` : "");
    return `M${x + r} ${y}h${w - 2 * r}${arc(r, r)}v${h - 2 * r}${arc(-r, r)}h${-(w - 2 * r)}${arc(-r, -r)}v${-(h - 2 * r)}${arc(r, -r)}Z`;
  },
};

function ellipse(cx, cy, rx, ry) {
  return `M${round(cx - rx)} ${cy}a${rx} ${ry} 0 1 0 ${2 * rx} 0a${rx} ${ry} 0 1 0 ${-2 * rx} 0Z`;
}

const source = process.argv[2];
if (!source) {
  console.error("Usage: node tools/generate-icons.mjs <lucide-static folder>");
  process.exit(1);
}

const nodes = JSON.parse(readFileSync(join(source, "icon-nodes.json"), "utf8"));
const lines = Object.entries(icons).map(([key, name]) => {
  const data = nodes[name].map(([shape, attributes]) => shapes[shape](attributes)).join("");
  return `  <StreamGeometry x:Key="Icon.${key}">${data}</StreamGeometry>`;
});

const target = join(dirname(fileURLToPath(import.meta.url)), "../src/ShintView.App/Theme/Icons.axaml");
writeFileSync(
  target,
  `<ResourceDictionary xmlns="https://github.com/avaloniaui"\n                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">\n${lines.join("\n")}\n</ResourceDictionary>\n`,
);
