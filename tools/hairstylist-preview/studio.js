// The first two dimensions locate the trimmed native cutout in the material atlas.
// The next four fit it to the 256 px bald painting. Dyes always share the same fit.
(() => {
    const root = document.getElementById('stylist-mirror');
    const find = selector => root.querySelector(selector);
    const styles = [
        ['Crop',178,168, 63,8,129,101,1],
        ['Long',168,178, 42,4,171,193,0],
        ['Ponytail',114,178, 62,4,152,184],
        ['Mohawk',130,178, 80,-15,94,99,2],
        ['Pageboy',178,155, 54,8,147,122],
        ['Topknot',113,178, 78,-19,100,103],
        ['Afro',178,159, 48,-3,156,122],
        ['Receding',178,136, 70,26,115,86],
        ['Pigtails',178,147, 30,6,195,163],
        ['Mid-length',173,178, 52,7,150,141],
        ['Long feather',134,178, 48,-9,167,192],
        ['Short',178,145, 55,9,140,103],
        ['Mullet',128,178, 59,5,136,166],
        ['Straight',144,178, 47,3,163,178],
        ['Knob',159,178, 57,0,140,140],
        ['Braids',114,178, 60,5,135,174],
        ['Spiked',175,178, 55,-9,142,123],
        ['Bald',0,0, 0,0,0,0,3]
    ];
    const dyes = [
        ['Black','#3b2c25',[[9,7,8],[49,32,27],[143,102,75]]],
        ['Red','#ae4c2c',[[40,15,12],[138,54,29],[239,147,80]]],
        ['Blond','#d3a85c',[[58,31,17],[177,125,66],[254,221,152]]],
        ['White','#dfd7ca',[[57,42,40],[163,147,139],[255,241,218]]]
    ];
    const select = find('select');
    for (const [label, start, end] of [['Human',0,9],['Elven',9,17],['Unstyled',17,18]]) {
        const group = document.createElement('optgroup');
        group.label = label;
        for (let i = start; i < end; i++) group.append(new Option(styles[i][0], String(i)));
        select.append(group);
    }
    const fields = [
        ['Horizontal',-32,32,0,'px'], ['Vertical',-32,32,0,'px'], ['Scale',75,125,100,'%']
    ];
    const inputs = fields.map(([label,min,max,initial,unit]) => {
        const wrap = document.createElement('label');
        const value = document.createElement('output');
        const input = document.createElement('input');
        input.type = 'range';
        input.min = min;
        input.max = max;
        input.value = initial;
        input.setAttribute('aria-label',label);
        wrap.append(label,value,input);
        find('.fit').append(wrap);
        return { input, value, unit };
    });
    const reset = document.createElement('button');
    reset.type = 'button';
    reset.textContent = 'Reset fit';
    find('.fit').append(reset);
    const tintButtons = dyes.map(([name, swatch], index) => {
        const button = document.createElement('button');
        button.type = 'button';
        const chip = document.createElement('span');
        chip.className = 'chip';
        chip.style.backgroundColor = swatch;
        chip.setAttribute('aria-hidden','true');
        button.append(chip, name);
        button.onclick = () => { dye = index; update(true); };
        find('.dyes').append(button);
        return button;
    });
    let style = 1, dye = 1;
    const fits = new Map();
    const tinted = new Map();
    const defaults = () => fields.map(f => f[3]);
    const currentFit = () => fits.get(style) || defaults();
    const layer = find('[data-layer]').getContext('2d');
    const reference = find('[data-reference]').getContext('2d');
    const loadImage = src => new Promise((resolve,reject) => {
        const img = new Image();
        img.onload = () => resolve(img);
        img.onerror = () => reject(new Error('A portrait asset could not be loaded.'));
        img.src = src;
    });
    let material, painted, original;
    // Give tall cuts room above the scalp. Extend only the top edge of the dark backdrop.
    const headroom = 24;
    function drawPainting(ctx, image, column, row, size) {
        ctx.drawImage(image,column*size,row*size,size,1,0,0,256,headroom);
        ctx.drawImage(image,column*size,row*size,size,size,0,headroom,256,256);
    }
    function dyedCutout(index, tone) {
        const key = index * dyes.length + tone;
        if (tinted.has(key)) return tinted.get(key);
        const [,w,h] = styles[index];
        const tile = document.createElement('canvas');
        tile.width = w;
        tile.height = h;
        const ctx = tile.getContext('2d');
        ctx.drawImage(material, index % 5 * 180, Math.floor(index / 5) * 180,w,h,0,0,w,h);
        const pixels = ctx.getImageData(0,0,w,h);
        const ramp = dyes[tone][2];
        for (let i=0; i<pixels.data.length; i+=4) {
            const shade = pixels.data[i];
            if (!pixels.data[i+3]) continue;
            if (pixels.data[i+2] > 127) {
                pixels.data[i+1] = shade * .96;
                pixels.data[i+2] = shade * .81;
            } else {
                const level = Math.max(0,Math.min(2,(shade-35)*2/207));
                const stop = Math.min(1,Math.floor(level));
                for (let c=0; c<3; c++)
                    pixels.data[i+c] = ramp[stop][c]+(ramp[stop+1][c]-ramp[stop][c])*(level-stop);
            }
        }
        ctx.putImageData(pixels,0,0);
        tinted.set(key,tile);
        return tile;
    }
    function update(save = false) {
        const [name,,,x,y,w,h,row] = styles[style];
        const bald = w === 0;
        const fit = currentFit();
        select.value = style;
        tintButtons.forEach((button,i) => {
            button.disabled = bald;
            button.setAttribute('aria-pressed',String(!bald && i === dye));
        });
        inputs.forEach(({ input, value, unit },i) => {
            input.value = fit[i];
            input.disabled = bald;
            value.value = fit[i]+unit;
        });
        reset.disabled = bald || !fits.has(style);
        if (painted) {
            drawPainting(layer,painted,0,3,256);
            if (!bald) {
                const scale = fit[2]/100;
                layer.drawImage(dyedCutout(style,dye),x+fit[0]+w*(1-scale)/2,headroom+y+fit[1],w*scale,h*scale);
            }
            const caption = find('[data-caption]');
            if (row !== undefined) {
                drawPainting(reference,painted,bald ? 0 : dye,row,256);
                caption.textContent = 'Full painting · '+name;
            } else {
                reference.drawImage(original,0,0,256,256);
                caption.textContent = 'Original creator portrait';
            }
            reference.canvas.setAttribute('aria-label',caption.textContent);
            layer.canvas.setAttribute('aria-label',bald ? 'Bald painted base' : name+' in '+dyes[dye][0].toLowerCase());
        }
        if (save && window.openai?.setWidgetState) {
            window.openai.setWidgetState({
                modelContent: { hairstyle: name, dye: bald ? null : dyes[dye][0], fit },
                privateContent: { style, dye, fits: Object.fromEntries(fits) }
            }).catch(() => {});
        }
    }
    function restore(state) {
        const saved = state?.privateContent;
        if (!saved || !styles[saved.style] || !dyes[saved.dye]) return;
        style = Number(saved.style);
        dye = Number(saved.dye);
        fits.clear();
        for (const [id,fit] of Object.entries(saved.fits || {}))
            if (styles[id] && Array.isArray(fit) && fit.length === 3 && fit.every((v,i) =>
                Number.isInteger(v) && v >= fields[i][1] && v <= fields[i][2]))
                fits.set(Number(id),fit);
        update();
    }
    select.onchange = () => { style = Number(select.value); update(true); };
    root.querySelectorAll('[data-step]').forEach(button => {
        button.onclick = () => {
            style = (style+Number(button.dataset.step)+styles.length)%styles.length;
            update(true);
        };
    });
    inputs.forEach(({input}) => {
        input.oninput = () => { fits.set(style,inputs.map(control => Number(control.input.value))); update(); };
        input.onchange = () => update(true);
    });
    reset.onclick = () => { fits.delete(style); update(true); };
    restore(window.openai?.widgetState);
    window.addEventListener('openai:set_globals',e => restore(e.detail?.globals?.widgetState));
    update();
    Promise.all([loadImage(hairMaterial),loadImage('painted.webp'),loadImage('original.webp')])
        .then(images => { [material,painted,original] = images; update(); })
        .catch(error => { find('.status').textContent = error.message; });
})();
