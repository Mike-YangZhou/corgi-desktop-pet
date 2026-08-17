"""Remove cross-cell sprite bleed by keeping only each cell's main connected shape."""
from collections import deque
from pathlib import Path
from PIL import Image


def remove_light_background(source: Path, destination: Path) -> None:
    """Turn a connected light-gray checker background into genuine transparency."""
    image = Image.open(source).convert("RGBA")
    pixels = image.load()
    width, height = image.size
    visited: set[tuple[int, int]] = set()
    queue: deque[tuple[int, int]] = deque()

    def is_background(x: int, y: int) -> bool:
        red, green, blue, _ = pixels[x, y]
        return max(red, green, blue) - min(red, green, blue) <= 18 and min(red, green, blue) >= 205

    for x in range(width):
        for y in (0, height - 1):
            if is_background(x, y) and (x, y) not in visited:
                visited.add((x, y)); queue.append((x, y))
    for y in range(height):
        for x in (0, width - 1):
            if is_background(x, y) and (x, y) not in visited:
                visited.add((x, y)); queue.append((x, y))

    while queue:
        x, y = queue.popleft()
        red, green, blue, _ = pixels[x, y]
        pixels[x, y] = (red, green, blue, 0)
        for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            nx, ny = x + dx, y + dy
            if 0 <= nx < width and 0 <= ny < height and (nx, ny) not in visited and is_background(nx, ny):
                visited.add((nx, ny)); queue.append((nx, ny))
    image.save(destination)
    print(f"Transparent background: {source.name} -> {destination.name}")


def repack_three_icons(source: Path, destination: Path) -> None:
    image = Image.open(source).convert("RGBA")
    pixels = image.load()
    width, height = image.size
    visited: set[tuple[int, int]] = set()
    components: list[list[tuple[int, int]]] = []
    for y in range(height):
        for x in range(width):
            if (x, y) in visited or pixels[x, y][3] == 0:
                continue
            points: list[tuple[int, int]] = []
            queue = deque([(x, y)]); visited.add((x, y))
            while queue:
                px, py = queue.popleft(); points.append((px, py))
                for dy in (-1, 0, 1):
                    for dx in (-1, 0, 1):
                        nx, ny = px + dx, py + dy
                        if (dx or dy) and 0 <= nx < width and 0 <= ny < height \
                                and (nx, ny) not in visited and pixels[nx, ny][3] > 0:
                            visited.add((nx, ny)); queue.append((nx, ny))
            components.append(points)
    icons = sorted(components, key=len, reverse=True)[:3]
    icons.sort(key=lambda points: sum(x for x, _ in points) / len(points))
    output = Image.new("RGBA", (900, 300), (0, 0, 0, 0))
    for index, points in enumerate(icons):
        xs, ys = zip(*points); left, top, right, bottom = min(xs), min(ys), max(xs) + 1, max(ys) + 1
        isolated = Image.new("RGBA", (right - left, bottom - top), (0, 0, 0, 0)); target = isolated.load()
        for x, y in points: target[x - left, y - top] = pixels[x, y]
        scale = min(260 / isolated.width, 260 / isolated.height)
        isolated = isolated.resize((round(isolated.width * scale), round(isolated.height * scale)), Image.Resampling.LANCZOS)
        output.alpha_composite(isolated, (index * 300 + (300 - isolated.width) // 2, (300 - isolated.height) // 2))
    output.save(destination)
    print(f"Repacked icons: {source.name} -> {destination.name}")


def clean(source: Path, destination: Path) -> None:
    image = Image.open(source).convert("RGBA")
    pixels = image.load()
    width, height = image.size
    output = Image.new("RGBA", image.size, (0, 0, 0, 0))
    visited: set[tuple[int, int]] = set()
    components: list[list[tuple[int, int]]] = []

    # Find complete shapes globally so ears or paws crossing an old grid boundary stay attached.
    for y in range(height):
        for x in range(width):
            if (x, y) in visited or pixels[x, y][3] == 0:
                continue
            component: list[tuple[int, int]] = []
            queue = deque([(x, y)])
            visited.add((x, y))
            while queue:
                px, py = queue.popleft()
                component.append((px, py))
                for dy in (-1, 0, 1):
                    for dx in (-1, 0, 1):
                        nx, ny = px + dx, py + dy
                        if (dx or dy) and 0 <= nx < width and 0 <= ny < height \
                                and (nx, ny) not in visited and pixels[nx, ny][3] > 0:
                            visited.add((nx, ny))
                            queue.append((nx, ny))
            components.append(component)

    dogs = sorted(components, key=len, reverse=True)[:16]
    dogs.sort(key=lambda points: sum(y for _, y in points) / len(points))
    ordered: list[list[tuple[int, int]]] = []
    for row in range(4):
        row_items = dogs[row * 4:(row + 1) * 4]
        row_items.sort(key=lambda points: sum(x for x, _ in points) / len(points))
        ordered.extend(row_items)

    bounds = []
    for points in ordered:
        xs, ys = zip(*points)
        bounds.append((min(xs), min(ys), max(xs) + 1, max(ys) + 1))
    cell_width, cell_height = width / 4, height / 4
    scale = min((cell_width - 16) / max(r - l for l, _, r, _ in bounds),
                (cell_height - 16) / max(b - t for _, t, _, b in bounds), 1.0)

    for index, (points, bounds_for_dog) in enumerate(zip(ordered, bounds)):
        left, top, right, bottom = bounds_for_dog
        isolated = Image.new("RGBA", (right - left, bottom - top), (0, 0, 0, 0))
        isolated_pixels = isolated.load()
        for x, y in points:
            isolated_pixels[x - left, y - top] = pixels[x, y]
        if scale < 1:
            isolated = isolated.resize((round(isolated.width * scale), round(isolated.height * scale)), Image.Resampling.LANCZOS)
        row, column = divmod(index, 4)
        cell_left, cell_top = round(column * cell_width), round(row * cell_height)
        cell_right, cell_bottom = round((column + 1) * cell_width), round((row + 1) * cell_height)
        paste_x = cell_left + (cell_right - cell_left - isolated.width) // 2
        paste_y = cell_top + (cell_bottom - cell_top - isolated.height) // 2
        output.alpha_composite(isolated, (paste_x, paste_y))

    output.save(destination)
    print(f"Cleaned sprite atlas: {source.name} -> {destination.name}")


def clean_per_cell(source: Path, destination: Path) -> None:
    """Keep the main shape in each cell without globally shrinking otherwise consistent frames."""
    image = Image.open(source).convert("RGBA")
    pixels = image.load(); width, height = image.size
    output = Image.new("RGBA", image.size, (0, 0, 0, 0)); target = output.load()
    for row in range(4):
        for column in range(4):
            left, right = round(column * width / 4), round((column + 1) * width / 4)
            top, bottom = round(row * height / 4), round((row + 1) * height / 4)
            visited: set[tuple[int, int]] = set(); largest: list[tuple[int, int]] = []
            for y in range(top, bottom):
                for x in range(left, right):
                    if (x, y) in visited or pixels[x, y][3] == 0: continue
                    points: list[tuple[int, int]] = []; queue = deque([(x, y)]); visited.add((x, y))
                    while queue:
                        px, py = queue.popleft(); points.append((px, py))
                        for dy in (-1, 0, 1):
                            for dx in (-1, 0, 1):
                                nx, ny = px + dx, py + dy
                                if (dx or dy) and left <= nx < right and top <= ny < bottom \
                                        and (nx, ny) not in visited and pixels[nx, ny][3] > 0:
                                    visited.add((nx, ny)); queue.append((nx, ny))
                    if len(points) > len(largest): largest = points
            for x, y in largest: target[x, y] = pixels[x, y]
    output.save(destination)
    print(f"Cleaned per-cell atlas: {source.name} -> {destination.name}")


if __name__ == "__main__":
    project = Path(__file__).resolve().parent.parent
    clean(project / "Assets" / "corgi-sprites.png", project / "Assets" / "corgi-sprites-clean.png")
    clean(project / "Assets" / "corgi-extra-sprites.png", project / "Assets" / "corgi-extra-sprites-clean.png")
    feeding_source = project / "Assets" / "corgi-feeding-source.png"
    if feeding_source.exists():
        clean_per_cell(feeding_source, project / "Assets" / "corgi-feeding-sprites-clean.png")
    food_source = project / "Assets" / "food-icons-source.png"
    if food_source.exists():
        transparent_food = project / "Assets" / "food-icons-transparent.png"
        remove_light_background(food_source, transparent_food)
        repack_three_icons(transparent_food, project / "Assets" / "food-icons.png")
