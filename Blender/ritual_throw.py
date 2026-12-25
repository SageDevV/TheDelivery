"""A coreografia do arremesso (Prólogo, 2026-12-25): a criatura e a Clear num relógio só, o T do NightmareRitual (s desde a porta).
Executado pelo build_ritual_actors.py, que já montou os dedos, a cinemática (solve/bake) e as curvas.
A Clear sai daqui com o deslocamento no quadril (origem = centro do símbolo): o voo é balístico, o corpo bate, quica e desliza.
Braços, pernas, cabeça e tranças não são desenhados quadro a quadro: perseguem a pose com inércia, peso e chão."""
T0, F, HIT, OPEN, END = 5.6, 10.15, 10.86, 15.45, 17.1      # começa, o golpe, bate no chão, a força a estica, fim
Z0, Z1, ZC = 8.7, 9.25, 2.75                                 # onde ela flutua, até onde é puxada, onde bate (m do centro)
sm = lambda a, b, t: (lambda x: x * x * (3 - 2 * x))(min(1.0, max(0.0, (t - a) / (b - a))))
def tracks(base, *keys):
    """Cada canal só tem chave onde foi citado: o ombro pode começar antes da mão."""
    C = {}
    for n, v in base.items():
        ks = {t: {n: d[n]} for t, d in keys if n in d}
        if not ks: C[n] = (lambda v: lambda t: v)(v); continue
        t0 = min(ks); ks.setdefault(min(T0 - 1, t0 - .01), {n: v}); C[n] = (lambda f, n: lambda t: f(t)[n])(curve(ks), n)
    f = lambda t: {n: f(t) for n, f in C.items()}
    f.ch = C; return f

# os apertos da garra: (instante, força). A criatura fecha a mão, a Clear convulsiona, o jogo toca o estalo — tudo neste relógio
GRIPS = ((6.80, .8), (7.42, .7), (7.92, .85), (8.42, 1.0), (9.30, 1.1))
def pul(t): return sum(a * (sm(q, q + .09, t) * math.exp(-max(0., t - q - .09) / .20)) for q, a in GRIPS)
if WHO == 'stalker':
    # ------------------------------------------------------------ mãos: (dobra de cada dedo, nó para trás, abertura). Garra = nó aberto e o resto em gancho; nunca punho
    TAL = ((58, 70, 74, 78, 40), (-24, -20, -20, -24, -12), 14); OPN = ((10, 14, 16, 18, 6), (-26, -22, -22, -28, -16), 19); GRP = ((74, 92, 98, 102, 78), (-18, -14, -14, -16, -6), 9); CRU = ((98, 136, 144, 150, 132), (-14, -8, -6, -4, 0), 3); IDX = ((8, 108, 120, 126, 64), (-10, -12, -10, -8, 0), 6)
    R = lambda s, **k: dict(rc=s[0], rb=s[1], rs=s[2], **k); L_ = lambda s, **k: dict(lc=s[0], lb=s[1], ls=s[2], **k)
    st = dict(hip=(0, .04, -.20), hrot=(16, 0, 4), spine=(40, 0, 4), neck=(0, 0, 0), gz=(14, 0, 0), lsh=(8, 10), rsh=(10, 16), lh=(.46, -.12, .72), rh=(-.24, -.62, .96), lel=(1, .5, .35), rel=(-1, .3, -.2),
              lf=(.25, -.45, -.9), rf=(.15, -.85, -.5), ln=(-.8, -.5, .1), rn=(.1, -.45, -.9), jaw=10, lq=.3, rq=.6, lk=(.13, -.10, .125), rk=(-.13, .14, .125), lkn=(.30, -1, 0), rkn=(-.30, -1, 0), lfd=(.2, -1, -.85), rfd=(-.3, -1, -.85), **L_(TAL), **R(IDX))
    act = tracks(st,
        # arranca: afunda um nada, e o corpo inteiro sobe com a mão; a garra abre e já morde
        (5.6, dict(hip=(0, .04, -.20), hrot=(16, 0, 4), spine=(40, 0, 4), gz=(14, 0, 0), rh=(-.24, -.62, .96), rf=(.15, -.85, -.5), rn=(.1, -.45, -.9), jaw=10, lk=(.13, -.10, .125), lh=(.46, -.12, .72), rsh=(10, 16), rel=(-1, .3, -.2), **R(IDX))),
        (5.72, dict(hip=(0, .02, -.215), spine=(43, 0, 3), rh=(-.23, -.66, .93), **R(TAL))), (5.93, dict(spine=(19, 0, 10), rh=(-.35, -.52, 1.22), rel=(-1, .15, .45), rf=(.12, -.96, .10), rn=(.16, -.10, -.98), rsh=(24, 6), jaw=30, gz=(4, 0, -4), **R(GRP))), (5.96, dict(hip=(.01, .09, -.07), hrot=(5, 0, 8), lh=(.54, .02, .84))),
        (6.15, dict(rh=(-.37, -.56, 1.07), jaw=15, gz=(14, 0, 3))), (6.22, dict(hip=(.01, .06, -.10), spine=(27, 0, 6), lk=(.13, -.10, .125), hrot=(10, 0, 4))),
        # o passo: entra na sala batendo o pé
        (6.36, dict(lk=(.155, -.25, .235), hip=(.0, -.02, -.10))), (6.47, dict(lk=(.17, -.38, .125))), (6.52, dict(hip=(.015, -.12, -.185), hrot=(15, 0, -4), spine=(35, 0, -2), rh=(-.34, -.70, 1.05), rf=(.16, -.95, -.08), rn=(.18, .06, -.98), jaw=20, gz=(16, 0, 6), rsh=(14, 20), lh=(.48, -.24, .70), **R(TAL))),
        # segundo puxão
        (6.74, dict(rh=(-.35, -.74, 1.01), hip=(.015, -.12, -.13), spine=(32, 0, -2))), (6.90, dict(rf=(.14, -.93, .22), rn=(.16, -.22, -.95), rh=(-.38, -.50, 1.24), spine=(19, 0, 9), hrot=(6, 0, 4), hip=(.01, -.04, -.09), jaw=28, gz=(6, 0, -8), rsh=(24, 6), lh=(.55, -.04, .86), **R(CRU))),
        (7.12, dict(rh=(-.23, -.90, 1.29), spine=(27, 0, 6), hrot=(10, 0, 0), hip=(.01, -.07, -.11), jaw=14, gz=(15, 0, -5), rf=(.10, -.95, .25), rn=(.14, -.25, -.95), rel=(-1, .2, .15), rsh=(20, 18), lh=(.50, -.16, .76), **R(GRP))),
        # a garra fecha em espasmos; entre um e outro os dedos se abrem e procuram mais
        (7.38, dict(rh=(-.21, -.96, 1.29), gz=(15, 0, -5), **R(TAL))), (7.53, dict(gz=(13, 4, 9), **R(CRU))), (7.70, dict(**R(GRP))), (7.88, dict(gz=(15, 2, 7), rf=(.02, -.95, .28), rn=(.32, -.27, -.91), **R(TAL))), (8.03, dict(gz=(12, -5, -11), **R(CRU))), (8.20, dict(**R(GRP))),
        (8.38, dict(gz=(15, -3, -8), rf=(.18, -.94, .26), rn=(-.08, -.28, -.95), **R(TAL))), (8.54, dict(rh=(-.21, -.95, 1.31), gz=(12, 0, 4), spine=(27, 0, 6), hip=(.01, -.07, -.11), hrot=(10, 0, 0), jaw=16, **R(CRU))),
        # na cara dela: a mão se abre inteira, os dedos fecham um a um, o indicador por último, e a boca abre atrás
        (8.74, dict(rh=(-.21, -.76, 1.07), rf=(.10, -.98, .14), rn=(.10, -.14, -.98), rsh=(22, 10), jaw=10, gz=(16, 0, 3), **R(OPN))), (8.86, dict(rc=(8, 12, 14, 24, 4), rb=OPN[1], rs=20)), (8.97, dict(rc=(8, 14, 34, 118, 8), rb=(-26, -22, -18, -8, -14), rs=17)), (9.07, dict(rc=(8, 36, 122, 144, 40), rb=(-24, -18, -8, -4, -10), rs=12)), (9.17, dict(rc=(8, 118, 142, 150, 100), rb=(-20, -8, -6, -4, -4), rs=7)), (9.29, dict(rc=(4, 138, 148, 152, 138), rb=(-16, -8, -6, -4, 0), rs=4, rh=(-.17, -.83, 1.10))),
        (9.05, dict(rh=(-.17, -.80, 1.09), rf=(.10, -.99, .08), rn=(.12, -.08, -.99), spine=(33, 0, 2), hip=(.0, -.10, -.13), jaw=17, gz=(15, 0, 0), hrot=(13, 0, 0))), (9.27, dict(jaw=42, gz=(6, 0, -3), spine=(39, 0, 0))), (9.40, dict(rh=(-.24, -.50, 1.12), rf=(.12, -.95, .28), rn=(.18, -.27, -.95), rel=(-1, .3, -.3), jaw=40, gz=(8, 0, -2), **R(CRU))),
        # arma: tudo vai para trás e para baixo, menos a cara, que não sai dela; a outra garra mira
        (9.44, dict(hip=(0, -.08, -.13), hrot=(8, 0, 0), spine=(26, 0, 0), lh=(.46, -.26, .84), rsh=(18, 12), rel=(-1, .3, -.4), lk=(.17, -.38, .125), rk=(-.13, .14, .125), lf=(.25, -.45, -.9), ln=(-.8, -.5, .1), rfd=(-.3, -1, -.85), lfd=(.2, -1, -.85), **L_(TAL))),
        (9.84, dict(hip=(-.05, .13, -.20), hrot=(-5, -4, -22), jaw=24, gz=(13, 0, 3))), (9.90, dict(spine=(-6, -6, -36), rsh=(24, -30), lsh=(16, 26), lh=(.14, -.68, 1.16), lf=(-.10, -.92, .36), ln=(-.15, -.38, -.9), **L_(OPN))), (9.96, dict(rh=(-.50, .17, 1.68), rel=(-1, .15, .55), rf=(-.10, .48, .87), rn=(.15, -.86, .48), **R(CRU))),
        (10.03, dict(hip=(-.05, .15, -.22), hrot=(-6, -4, -25), spine=(-9, -6, -40), rsh=(26, -32), rh=(-.51, .22, 1.69), rf=(-.12, .64, .76), rn=(.10, -.76, .64), lk=(.17, -.40, .15), jaw=30, gz=(12, 0, 4), rq=1.0, lh=(.12, -.74, 1.18))),
        # o golpe: o pé esmaga o chão, o quadril vira, o tronco cai junto, o ombro joga o braço, a mão ainda está fechada; só no fim os dedos estouram abertos
        (10.06, dict(lk=(.17, -.50, .235), lfd=(.12, -1, -.7))), (10.11, dict(lk=(.17, -.72, .125), lfd=(.15, -1, -.85), hrot=(6, 0, 4), hip=(.02, -.12, -.20), spine=(16, 0, -8), rh=(-.34, -.36, 1.70), rf=(-.08, .10, 1), rn=(.02, -1, .10), rel=(-1, .1, .25), rsh=(18, 6), rk=(-.13, .14, .125), **R(CRU))),
        (F, dict(hrot=(18, 4, 22), hip=(.08, -.30, -.27), spine=(46, 4, 24), rsh=(6, 40), rh=(.20, -1.08, 1.27), rf=(.22, -.95, .22), rn=(.20, -.18, -.96), rel=(-1, .1, -.1), jaw=45, gz=(8, 0, 0), rk=(-.13, .14, .16), rfd=(-.2, -.9, -1.1), lh=(.34, -.30, 1.08), lsh=(12, 0), lf=(.4, -.5, -.7), ln=(-.7, -.6, 0), rc=(60, 90, 100, 110, 50), rb=(-20, -16, -16, -18, -8), rs=10)),
        (10.19, dict(rc=(-6, 0, 4, 8, 0), rb=(-24, -20, -20, -26, -16), rs=20, **L_(TAL))), (10.27, dict(hip=(.11, -.39, -.33), hrot=(22, 5, 27), spine=(53, 6, 31), rh=(.46, -.98, .76), rf=(.48, -.55, -.68), rn=(-.25, .65, -.70), rk=(-.14, .13, .20), rfd=(-.1, -.7, -1.45), lh=(.56, -.02, 1.02))),
        (10.46, dict(rh=(.54, -.84, .58), spine=(56, 6, 34), hip=(.11, -.40, -.35), rf=(.34, -.55, -.76), rn=(.2, .72, -.62), jaw=44, rq=.6, rc=(20, 26, 30, 34, 12), rb=(-24, -20, -20, -24, -14), rs=16)),
        # não descansa: ergue a cara, abre os braços e vem. Dois passos que batem no chão e o rugido, até a luz falhar
        (10.76, dict(rh=(-.06, -1.02, .64), spine=(52, 2, 14), hrot=(22, 1, 12), hip=(.02, -.46, -.31), jaw=36, gz=(-2, 0, 6), rf=(-.1, -.70, -.70), rn=(.45, .1, -.88), rk=(-.14, .13, .20), rel=(-1, .3, .2), lh=(.58, -.44, .88), lel=(1, .4, .5), rsh=(30, 10), lsh=(30, 6), **R(TAL))),
        (10.92, dict(rk=(-.15, .06, .25))), (11.08, dict(rk=(-.18, -.52, .30), rh=(-.50, -.78, .84), rfd=(-.2, -1, -.5), hip=(.02, -.64, -.22))), (11.21, dict(rk=(-.19, -1.04, .125), rfd=(-.3, -1, -.85))), (11.25, dict(hip=(-.02, -.86, -.31), hrot=(22, -3, -10), spine=(54, -4, -10), rh=(-.60, -1.10, .74), lh=(.56, -1.22, .84), gz=(-2, 3, -8), jaw=34, rel=(-1, .3, .6), rf=(-.40, -.45, -.80), rn=(.6, -.78, .05), lf=(.40, -.55, -.75), ln=(-.6, -.78, .05), lk=(.17, -.72, .125))),
        (11.44, dict(hip=(.0, -1.00, -.23), lk=(.17, -.76, .17))), (11.58, dict(lk=(.19, -1.16, .30), lfd=(.2, -1, -.5))), (11.71, dict(lk=(.20, -1.58, .125), lfd=(.2, -1, -.85))), (11.75, dict(hip=(.03, -1.36, -.31), hrot=(22, 3, 10), spine=(56, 4, 9), rh=(-.52, -1.86, .80), lh=(.58, -1.62, .70), gz=(0, -3, 6), jaw=32, rel=(-1, .3, .7), lel=(1, .3, .7), rf=(-.40, -.45, -.80), lf=(.40, -.45, -.80), **L_(TAL))),
        (12.00, dict(hip=(.0, -1.44, -.18), hrot=(14, 0, 0), spine=(38, 0, 0), rh=(-.56, -1.90, .98), lh=(.58, -1.86, 1.02), rf=(-.18, -.80, .50), lf=(.20, -.80, .46), rn=(.45, -.50, -.72), ln=(-.45, -.50, -.72), gz=(-6, 0, -4), jaw=47, rsh=(34, 0), lsh=(34, 0), rk=(-.19, -1.04, .125), **R(OPN), **L_(OPN))),
        (12.18, dict(rk=(-.19, -1.5, .28))), (12.34, dict(rk=(-.19, -2.0, .125))), (12.45, dict(hip=(-.03, -1.82, -.24), hrot=(16, -2, -8), spine=(42, -2, -6), rh=(-.60, -2.26, .96), lh=(.60, -2.20, .84), jaw=45, gz=(-2, 2, -8), lkn=(.20, -1, 0), rkn=(-.20, -1, 0))),
        # firma o outro pé à frente, ergue a cara e ruge para ela até acabar o ar; as garras vêm para a frente, uma mais alta que a outra
        (12.62, dict(lk=(.17, -1.90, .26), lfd=(.12, -1, -.6))), (12.90, dict(lk=(.13, -2.32, .125), lfd=(.10, -1, -.85))), (13.05, dict(hip=(.0, -2.10, -.21), hrot=(14, 1, 16), spine=(33, 1, -6), rh=(-.62, -2.54, 1.10), lh=(.60, -2.42, .86), rel=(-1, .3, .35), lel=(1, .4, .2), rf=(-.12, -.84, .42), lf=(.20, -.86, .10), rn=(.36, -.42, -.80), ln=(-.42, -.24, -.86), jaw=50, gz=(-12, 0, 7), rsh=(36, 4), lsh=(30, 4), rq=1.0, lq=1.0, lkn=(.06, -1, 0), rkn=(-.10, -1, 0))),
        (13.65, dict(hip=(-.02, -2.14, -.23), spine=(40, -1, -12), hrot=(16, -1, 12), rh=(-.56, -2.66, .98), lh=(.62, -2.50, .92), jaw=47, gz=(-3, 0, -8))), (14.20, dict(spine=(44, 0, -4), hip=(.0, -2.16, -.24), hrot=(17, 0, 15), jaw=41, gz=(4, 0, 4), rq=.8, lq=.8)),
        # o ar acaba: a boca vai fechando, os braços descem, ele se ergue o quanto o corpo torto deixa e fica de pé, olhando para ela
        (14.55, dict(jaw=28, gz=(8, 0, 2), rh=(-.50, -2.56, .80), lh=(.54, -2.46, .74), rf=(-.10, -.70, -.60), lf=(.12, -.66, -.66), rn=(.55, -.50, -.50), ln=(-.55, -.50, -.50), rsh=(28, 8), lsh=(28, 8))),
        (15.15, dict(hip=(.01, -2.12, -.155), hrot=(12, 0, 18), spine=(34, 0, -8), rh=(-.42, -2.42, .70), lh=(.48, -2.34, .66), rel=(-1, .5, .30), lel=(1, .5, .30), rf=(-.16, -.50, -.85), lf=(.20, -.50, -.85), rn=(.72, -.55, .10), ln=(-.72, -.55, .10), rsh=(20, 14), lsh=(20, 14), jaw=17, gz=(12, 0, 0), rq=.4, lq=.4, **R(TAL), **L_(TAL))),
        (18.5, dict(hip=(-.02, -2.12, -.16), hrot=(12, 0, 14), spine=(36, 0, -10), gz=(11, 0, 8))), (22.5, dict(hip=(.03, -2.12, -.15), hrot=(12, 0, 20), spine=(33, 0, -5), gz=(8, 0, -7))), (27.0, dict(hip=(-.01, -2.13, -.17), hrot=(13, 0, 15), spine=(38, 0, -8), gz=(4, 0, 6), jaw=22)), (33.8, dict(hip=(.0, -2.13, -.17), hrot=(13, 0, 16), spine=(36, 0, -8), gz=(3, 0, 0), jaw=26)))
    DLY = (.0, .012, .026, .042, .008)   # o mindinho puxa a fila, o indicador fecha por último
    def fn(t):
        t += T0; p = act(t); u = pul(t) * (t < 9.6); br = math.sin(2 * math.pi * (t * float(np.interp(t, [10, 10.6, 12.5], [.45, .95, .8])) - .38 * max(0., t - 14.6))); eff = float(np.interp(t, [5.6, 5.9, 7, 9.4, 10.0, 10.16, 10.5, 11.5, 12.6, 14.2, 15.3], [.6, 1.3, 1.0, 1.6, 2.2, 0, .8, .5, 1.2, 1.0, .15])); big = float(np.interp(t, [10.2, 10.8, 13, 15], [1, 2.2, 1.8, 1.5]))
        for o in 'lr': p[o + 'c'] = np.array([act.ch[o + 'c'](t + DLY[i])[i] for i in range(5)])
        add(p, 'spine', (7 * u + 1.8 * br * big + .7 * nse(t * .8, 1) + .7 * eff * nse(t * 9, 2), 1.3 * nse(t * .6, 3) + .5 * eff * nse(t * 7, 33), 1.3 * nse(t * .5, 4) - 3 * u)); add(p, 'hip', (.010 * nse(t * .5, 9), .008 * nse(t * .4, 10), .006 * br - .018 * u)); add(p, 'lsh', (2.5 * br * big + 5 * u, 0)); add(p, 'rsh', (2.0 * br * big + 6 * u, -4 * u))
        add(p, 'rh', np.array([nse(t * 10, 11), nse(t * 9, 12), nse(t * 12, 13)]) * .0065 * eff + np.array([nse(t * .7, 14), 0, nse(t * .8, 15)]) * .010 + np.array([-.01, .055, .015]) * u); add(p, 'lh', np.array([nse(t * .6, 17), nse(t * .5, 18), .5 * nse(t * .7, 19)]) * .022 + np.array([.02, .03, .03]) * u + np.array([nse(t * 9, 21), nse(t * 10, 22), nse(t * 8, 23)]) * .003 * eff)
        add(p, 'lc', [9 * nse(t * 1.3, 20 + i) + 26 * u for i in range(5)]); add(p, 'rc', [(2 if i == 0 else 5) * nse(t * 1.6, 40 + i) for i in range(5)]); g = p.pop('gz'); s_, h_ = p['spine'], p['hrot']   # a cara não sai dela: o pescoço desfaz o que o tronco faz
        p['head'] = np.array([np.clip(g[0] - (s_[0] + h_[0]) * .92, -64, 34) + 1.2 * nse(t * 1.1, 5) + 1.0 * eff * nse(t * 11, 6), g[2] + 1.6 * nse(t * .7, 7) + .8 * eff * nse(t * 8, 26), np.clip(g[1] - (s_[2] + h_[2]) * .9, -62, 62) + 1.6 * nse(t * .9, 8) + .8 * eff * nse(t * 10, 27)])
        p['jaw'] = max(0, p['jaw'] + 6 * u + 1.5 * br + 2.4 * nse(t * 13, 60) * float(np.interp(p['jaw'], [8, 26], [.2, 1]))); return p
    bake('Arremesso', fn, 28.2); SHOTS += [('Arremesso', t - T0) for t in (5.6, 5.93, 6.36, 6.52, 6.9, 7.53, 8.2, 8.86, 9.07, 9.3, 9.9, 10.03, 10.1, 10.15, 10.2, 10.28, 10.46, 11.1, 11.25, 11.75, 12.0)]

else:
    # ------------------------------------------------------------ poses em volta do corpo (quadril em pé, tronco no prumo): o mundo vem depois
    H0 = HEAD['Hips'].copy(); LIM = (('lh', 'Left', 'Arm', 'ForeArm', 'Hand', 1), ('rh', 'Right', 'Arm', 'ForeArm', 'Hand', -1), ('lk', 'Left', 'UpLeg', 'Leg', 'Foot', 1), ('rk', 'Right', 'UpLeg', 'Leg', 'Foot', -1)); DIRS = ('lel', 'rel', 'lf', 'rf', 'ln', 'rn', 'lkn', 'rkn', 'lfd', 'rfd')
    def body(q):
        """Uma pose antiga (no mundo) reescrita em volta do corpo."""
        R, x, o = eul(q['hrot']), np.asarray(q['hip'], float), dict(q); o['hip'] = o['hrot'] = (0, 0, 0)
        for n in ('lh', 'rh', 'lk', 'rk'): o[n] = tuple(R.T @ (np.asarray(q[n], float) - H0 - x) + H0)
        for n in DIRS: o[n] = tuple(R.T @ np.asarray(q[n], float))
        return o
    up = dict(S0, head=(4, 0, 0), lk=(.10, .02, .15), rk=(-.10, .04, .15), lfd=(.12, -.8, -1.5), rfd=(-.12, -.8, -1.5))
    # suspensa: o puxão é no peito; a cabeça e os braços vêm atrás dele
    yank = dict(spine=(-24, 0, 0), head=(-30, 3, 5), lsh=(9, -4), rsh=(9, -4), lh=(.40, .05, .98), rh=(-.38, .10, .95), lel=(.5, 1, -.5), rel=(-.5, 1, -.5), lf=(.35, -.2, -.9), rf=(-.35, -.1, -.9), ln=(-.8, -.5, 0), rn=(.8, -.5, 0), lc=(6, 4, 8, 6, 0), rc=(4, 6, 6, 10, 0), ls=15, rs=15, lb=(-14, -12, -12, -16, -10), rb=(-14, -12, -12, -16, -10), lq=.3, rq=.3, lfd=(.1, -.55, -1.3), rfd=(-.1, -.5, -1.3))
    claw = dict(spine=(-13, -4, 3), head=(-22, -8, -6), lh=(.075, -.16, 1.36), rh=(-.085, -.17, 1.31), lel=(1, -.35, -.55), rel=(-1, -.2, -.75), lf=(-.60, .30, .55), rf=(.62, .32, .50), ln=(-.25, 1, .1), rn=(.25, 1, 0), lc=(78, 88, 94, 98, 40), rc=(84, 92, 96, 102, 44), lb=(-18, -14, -14, -16, -4), rb=(-18, -14, -14, -16, -4), lq=.7, rq=.7, ls=7, rs=8)
    arch = dict(spine=(-33, 2, 3), head=(-44, 4, -8), lsh=(4, -22), rsh=(4, -22), lh=(.50, .34, 1.12), rh=(-.47, .38, 1.04), lel=(.3, 1, -.3), rel=(-.3, 1, -.3), lf=(.55, .75, -.2), rf=(-.5, .8, -.35), ln=(.2, -.4, -.9), rn=(-.2, -.4, -.9), lc=(8, 14, 16, 24, 6), rc=(12, 12, 18, 22, 8), lb=(-18, -14, -14, -18, -12), rb=(-18, -14, -14, -18, -12), lq=.5, rq=.5, ls=17, rs=17, lk=(.13, .36, .27), rk=(-.10, .22, .15), lfd=(.1, .2, -1), rfd=(-.1, 0, -1))
    # o golpe entra na barriga: o corpo dobra em C e tudo o que é leve fica para trás, na direção dela
    fold = dict(spine=(50, 0, -4), head=(30, 0, 4), lsh=(0, 30), rsh=(0, 30), lh=(.20, -.60, 1.20), rh=(-.13, -.62, 1.06), lel=(1, .3, -.3), rel=(-1, .3, -.3), lf=(-.05, -1, .10), rf=(.05, -1, -.05), ln=(-.3, 0, -1), rn=(.3, 0, -1), lc=(22, 32, 40, 48, 18), rc=(26, 34, 40, 46, 18), lb=(0, 0, 0, 0, 0), rb=(0, 0, 0, 0, 0), lq=0, rq=0, ls=7, rs=7, lk=(.12, -.72, .72), rk=(-.10, -.62, .50), lkn=(.15, -.5, 1), rkn=(-.15, -.5, 1), lfd=(.05, -.8, .7), rfd=(-.05, -.95, .2))
    # no ar ela procura o chão: um braço abre atrás, o outro cobre a cabeça
    seek = dict(lc=(12, 16, 20, 28, 8), rc=(16, 18, 24, 30, 10), lb=(-12, -8, -8, -12, -8), rb=(-12, -8, -8, -12, -8), ls=14, rs=14, spine=(25, 7, 10), head=(20, -4, -14), lsh=(4, 0), rsh=(4, -16), lh=(.40, -.34, 1.40), rh=(-.52, .26, 1.18), lel=(1, .2, -.5), rel=(-.4, 1, -.4), lf=(.2, -.75, .6), rf=(-.6, .75, -.1), ln=(-.4, -.4, -.8), rn=(-.1, .3, -1), lk=(.16, -.60, .66), rk=(-.13, -.42, .36), lfd=(.1, -.7, .8), rfd=(-.1, -1, -.1))
    tuck = dict(spine=(34, -5, 4), head=(36, 2, -8), lh=(.34, -.30, 1.50), rh=(-.58, .10, 1.24), lk=(.18, -.46, 1.02), rk=(-.15, -.62, .74), lfd=(.1, -.2, 1), rfd=(-.1, -.7, .7))
    over = dict(spine=(44, -6, 6), head=(34, 0, 10), lh=(.46, -.12, 1.56), rh=(-.58, .02, 1.42), lk=(.22, -.40, 1.30), rk=(-.18, -.66, .98), lfd=(.2, .2, 1), rfd=(-.1, -.5, .9))
    slap = dict(spine=(6, 4, -4), head=(-9, 4, 14), lh=(.52, .06, 1.52), rh=(-.60, .04, 1.18), lk=(.26, -.12, .26), rk=(-.20, -.26, .20), lkn=(.45, -1, .1), rkn=(-.35, -1, .1), lfd=(.4, -.7, -.7), rfd=(-.3, -.9, -.4), lsh=(6, 0), rsh=(0, 0), lel=(.5, .6, .2), rel=(-.5, 1, -.2), lf=(.5, -.1, .8), rf=(-.9, .1, .1), ln=(.2, 1, .1), rn=(0, 1, 0), lc=(16, 22, 26, 32, 12), rc=(14, 20, 26, 34, 12), lb=(-6, -4, -4, -6, -4), rb=(-6, -4, -4, -6, -4), ls=11, rs=12)
    # como o corpo fica: torto, um joelho caído para o lado, um braço no ventre e o outro largado por cima da cabeça
    limp = dict(spine=(-4, 9, -7), head=(2, -6, 46), lh=(.40, .06, 1.70), rh=(-.10, -.15, 1.05), lel=(1, .6, -.1), rel=(-1, .2, -.4), lf=(.30, .10, 1), rf=(.95, -.12, .10), ln=(.1, -1, .1), rn=(.05, 1, .1), lk=(.34, -.10, .40), rk=(-.13, .06, .12), lkn=(1, -.45, .1), rkn=(-.2, -1, 0), lfd=(.75, -.45, -.8), rfd=(-.75, -.55, -.7), lc=(38, 50, 60, 68, 32), rc=(32, 46, 56, 64, 30), lb=(4, 2, 0, -2, 0), rb=(4, 2, 0, -2, 0), ls=3, rs=4)
    still = dict(lb=(0,) * 5, rb=(0,) * 5, lq=0., rq=0.); star = Pz(star, **still); star_b, pull_b = body(star), body(Pz(star, spine=(-15, 0, 0), head=(-14, 0, 6), lc=(4, 8, 8, 12, 2), rc=(6, 6, 10, 12, 2), lb=(-14, -10, -10, -14, -10), rb=(-14, -10, -10, -14, -10), lq=.9, rq=.9, ls=16, rs=16)); only = lambda q: {n: v for n, v in q.items() if n not in ('hip', 'hrot')}
    act = tracks(only(up), (5.6, dict(yank, spine=(-10, 0, 0), head=(-8, 0, 2), lh=(.32, .02, .92), rh=(-.31, .05, .90))), (5.80, yank), (6.02, dict(yank, spine=(6, 0, 0), head=(16, 2, -4), lh=(.46, -.04, 1.18), rh=(-.42, .02, 1.12))), (6.22, dict(lh=(.30, -.16, 1.30), rh=(-.26, -.10, 1.22))), (6.46, claw), (6.74, claw), (6.90, dict(claw, spine=(-27, 2, 2), head=(-38, 4, 6))), (7.14, claw), (7.9, dict(claw, head=(-14, 6, 7), spine=(-9, 5, -3))), (8.9, dict(claw, head=(-28, -4, -4), spine=(-17, 0, 2))), (9.40, dict(claw, spine=(-18, 0, 2))), (9.78, arch), (10.06, dict(arch, spine=(-40, 2, 3), head=(-52, 3, -6))), (10.24, fold), (10.36, dict(fold, spine=(47, 2, -2))), (10.60, seek), (HIT, tuck), (11.02, over), (11.28, slap), (11.48, dict(slap, spine=(-3, 6, -5), head=(4, 0, 30), lh=(.48, .06, 1.62), rh=(-.42, -.08, 1.12))), (12.0, limp),
                 (12.95, limp), (13.45, dict(limp, head=(13, -4, 34), spine=(3, 8, -7), rh=(-.15, -.17, 1.10))), (13.95, dict(limp, head=(18, -3, 27), spine=(6, 8, -6), rh=(-.18, -.18, 1.13))), (14.45, dict(limp, head=(0, -6, 50))), (OPEN + .06, limp), (OPEN + .62, pull_b), (OPEN + 1.05, dict(pull_b, spine=(-9, 0, 0))), (OPEN + 1.45, star_b))
    legs = tracks(dict(a=0.0), (T0, dict(a=0.0)), (6.1, dict(a=1.0)), (9.4, dict(a=.9)), (9.8, dict(a=0.0)))   # o esperneio
    rot_ = tracks(dict(r=(0, 0, 0)), (T0, dict(r=(0, 0, 0))), (5.68, dict(r=(4, 0, 0))), (5.92, dict(r=(-17, 0, 4))), (6.15, dict(r=(-3, 0, -3))), (6.75, dict(r=(-5, 0, 0))), (6.92, dict(r=(-17, 2, -4))), (7.6, dict(r=(-6, 3, -5))), (9.35, dict(r=(-10, -2, 3))), (9.8, dict(r=(13, 0, 2))), (10.08, dict(r=(17, 0, 1))), (10.24, dict(r=(4, 3, -4))), (10.55, dict(r=(-36, 9, -12))), (HIT, dict(r=(-74, 16, -24))), (11.04, dict(r=(-103, 10, -33))), (11.18, dict(r=(-107, 2, -39))), (11.40, dict(r=(-91, -5, -47))), (11.75, dict(r=(-89, 3, -53))), (12.05, dict(r=(-90, 0, -54))), (OPEN, dict(r=(-90, 0, -54))), (OPEN + .75, dict(r=(-90, 0, -9))), (OPEN + 1.3, dict(r=(-90, 0, 0))))
    y0, dF = .80, HIT - F; vy = (-.50 - y0 + 4.905 * dF * dF) / dF; V0 = (Z1 - ZC) / (dF - .03); V1 = 6.3; STOP = 2 * ZC / V1
    lifted = tracks(dict(y=0.0), (T0, dict(y=.01)), (5.69, dict(y=.015)), (5.90, dict(y=.34)), (6.08, dict(y=.26)), (6.40, dict(y=.30)), (6.75, dict(y=.31)), (6.92, dict(y=.57)), (7.12, dict(y=.49)), (7.6, dict(y=.54)), (9.0, dict(y=.74)), (9.45, dict(y=.76)), (F, dict(y=y0)))
    def root(t):
        """Quadril: altura acima do prumo, metros até o centro, e o desvio lateral. No ar é só gravidade."""
        sway = sm(T0, 6.6, t) * (1 - sm(9.4, 9.9, t)); u = sway * (.045 * math.sin(t * 1.35) + .012 * nse(t * 3, 77)); bob = sway * (.030 * math.sin(t * 2.2) + .012 * nse(t * 4, 78))
        if t < F: z = Z0 + (Z1 - Z0) * sm(9.32, 10.12, t) + .05 * sway * math.sin(t * .9); u += .38 * sm(9.0, 9.5, t); return np.array([-u, -z, lifted(t)['y'] + bob])
        a = t - F
        if t < HIT: return np.array([-.38 + .48 * max(0, a - .03 * (1 - math.exp(-a / .03))) / (dF - .03), -(Z1 - V0 * (a - .03 * (1 - math.exp(-a / .03)))), y0 + vy * a - 4.905 * a * a])
        a = t - HIT; s = min(1, a / STOP); z = ZC * (1 - s) ** 2; b = .10 * math.exp(-a * 5) * abs(math.sin(math.pi * a / .24)); return np.array([.10 * (1 - sm(HIT, HIT + 1.1, t)) , -z, -.785 + b])
    # ------------------------------------------------------------ inércia: pontas dos braços e pernas, tronco e cabeça
    STIFF = curve({5.6: dict(k=70.), 6.4: dict(k=110.), 9.4: dict(k=90.), 9.7: dict(k=38.), 10.12: dict(k=42.), F: dict(k=10.), 10.30: dict(k=16.), 10.46: dict(k=75.), HIT - .04: dict(k=85.), HIT + .02: dict(k=20.), 11.25: dict(k=24.), 11.5: dict(k=40.), 12.0: dict(k=70.), OPEN: dict(k=70.), OPEN + .15: dict(k=36.), OPEN + 1.0: dict(k=120.), END: dict(k=260.)}); SIM = {}; HZ = 240
    def step(t, dt):
        q = act(t); e = np.asarray(rot_(t)['r'], float); x = root(t); s = SIM; kick = legs(t)['a']
        add(q, 'lk', np.array([.02 * nse(t * 1.3, 14), -.13 * math.sin(t * 5.1), .09 * max(0, math.sin(t * 5.1 + .6))]) * kick); add(q, 'rk', np.array([.02 * nse(t * 1.2, 23), .13 * math.sin(t * 5.1 + .5), .09 * max(0, -math.sin(t * 5.1 + .9))]) * kick)
        if t < 9.62:
            u = pul(t); w = 1 if math.sin(t * 5.3) > 0 else -1; add(q, 'spine', (-15 * u, 4 * w * u, 0)); add(q, 'head', (-13 * u, 0, 9 * w * u)); add(q, 'lk', np.array([.02, -.10, .13]) * u); add(q, 'rk', np.array([-.02, -.03, .09]) * u); add(q, 'lsh', (9 * u, 0)); add(q, 'rsh', (9 * u, 0)); x = x + np.array([0, -.03 * u, .035 * u])
            for o, sg_, ev in (('l', 1, (7.04, 7.66, 8.20, 8.92)), ('r', -1, (7.28, 7.78, 8.62, 9.10))):
                k = sum(math.sin(math.pi * (t - e_) / .30) ** 2 for e_ in ev if e_ < t < e_ + .30); add(q, o + 'h', np.array([.075 * sg_, -.075, -.055]) * k); add(q, o + 'c', np.array([-62, -66, -66, -64, -30]) * k + 22 * u); add(q, o + 's', 8 * k)
        if 12.1 < t < 12.75: tw = lambda a, l: math.sin(math.pi * min(1, max(0, (t - a) / l))) ** 2; add(q, 'rc', np.array([18, 30, 22, 8, 6]) * tw(12.12, .16) + np.array([10, 20, 26, 16, 4]) * tw(12.36, .22))
        if 13.2 < t < 14.4: add(q, 'lc', np.array([26, 34, 30, 22, 10]) * math.sin(math.pi * sm(13.2, 14.4, t)) ** 2)   # tenta se arrastar: os dedos raspam a pedra e soltam   # o último espasmo dos dedos
        for o, z in (('l', 0), ('r', 9)): add(q, o + 'h', np.array([nse(t * 7, 11 + z), nse(t * 6, 12 + z), nse(t * 8, 13 + z)]) * (.014 if t < F else .006 if t > 12 else 0)); add(q, o + 'c', [(11 if t < F else 5) * nse(t * 4, 50 + z + i) for i in range(5)])
        add(q, 'spine', (2.2 * nse(t * 1.6, 1) + 1.2 * nse(t * 8, 2), 3 * nse(t * 1.1, 3), 3 * nse(t * .9, 4)) if t < F else (-5.0 * sm(11.7, 12.3, t) * (1 - sm(OPEN + .8, OPEN + 1.4, t)) * (.5 - .5 * math.cos(2 * math.pi * (t - 11.8) * .8)), 0, 0)); 
        if t < F: add(q, 'head', (3.5 * nse(t * 1.8, 5) + 1.5 * nse(t * 9, 6), 3 * nse(t * 1.3, 7), 5 * nse(t * 1.5, 8)))
        R = eul(e); v = (x - s['x']) / dt if 'x' in s else np.zeros(3); a = (v - s['v']) / dt if 'v' in s else np.zeros(3); s['x'], s['v'] = x, v; ab = np.clip(R.T @ a, -130, 130)
        # tronco e cabeça: molas; a aceleração do quadril os deixa para trás
        for n, w, zt, k in (('spine', 17, .62, .16), ('head', 13, .42, .30)):
            tg = np.asarray(q[n], float) + np.array([k * ab[1], -k * ab[0], 0]); y, vv = s.get(n, (np.asarray(q[n], float), np.zeros(3))); vv = vv + (w * w * (tg - y) - 2 * zt * w * vv) * dt; y = y + vv * dt; s[n] = (y, vv); lim = 62 if n == 'spine' else 58; hold = sm(OPEN + 1.1, END - .15, t); q[n] = np.clip(y, -lim, lim) * (1 - hold) + np.asarray(q[n], float) * hold
        W = lambda p: H0 + x + R @ (np.asarray(p, float) - H0); p = dict(q); p['hip'], p['hrot'] = x, e
        for n in DIRS: p[n] = R @ np.asarray(q[n], float)
        for n in ('lh', 'rh', 'lk', 'rk'): p[n] = W(q[n])
        G, P = solve(p)
        if t > HIT - .02:   # nada do tronco nem da cabeça entra no piso; o corpo rola por cima do que encostou
            dz = max(0.0, max(r - P[b][2] for b, r in GR.items())); d0 = s.get('dz', 0.0); s['dz'] = dz if dz > d0 else d0 + (dz - d0) * min(1, dt * 16); dz = s['dz']; p['hip'] = x = x + np.array([0, 0, dz]); 
            for n in ('lh', 'rh', 'lk', 'rk'): p[n] = p[n] + np.array([0, 0, dz])
            P = {b: o + np.array([0, 0, dz]) for b, o in P.items()}
        k = float(STIFF(t)['k']); hold = sm(OPEN + 1.0, END - .15, t)
        for n, sd, a0, a1, a2, sg in LIM:
            leg = n[1] == 'k'; S = P[sd + a0]; L = np.linalg.norm(HEAD[sd + a1] - HEAD[sd + a0]) + np.linalg.norm(HEAD[sd + a2] - HEAD[sd + a1]); g = np.asarray(p[n], float); kk = k * (.8 if leg else 1.15); y, vv, g0 = s.get(n, (g, np.zeros(3), g)); vg_ = (g - g0) / dt; gr = 9.81 * (1 - min(1, kk / 60))
            vv = vv + (kk * (g - y) - 1.35 * math.sqrt(kk) * (vv - vg_ * min(1, kk / 90)) - np.array([0, 0, gr])) * dt; y = y + vv * dt; d = y - S; l = np.linalg.norm(d); u = d / max(l, 1e-6)
            if l > .985 * L: y = S + u * .985 * L; vs = (S - s.get(n + 's', S)) / dt; out = float((vv - vs) @ u); vv = vv - u * max(0, out)
            s[n + 's'] = S.copy(); fl = .085 if leg else .036
            if y[2] < fl:
                y[2] = fl
                if vv[2] < 0: vv[2] *= -.28
                vv[:2] *= math.exp(-dt * 5)
            if not leg:   # a mão não entra no tronco
                A_, B_ = P['Hips'], P['neck']; ax = B_ - A_; h = float(np.clip((y - A_) @ ax / (ax @ ax), 0, 1)); c = A_ + ax * h; r = y - c; m = np.linalg.norm(r)
                if m < .135:
                    y = c + r / max(m, 1e-6) * .135
                    if y[2] < fl: hz = np.array([r[0], r[1], 0]); hz = hz / max(np.linalg.norm(hz), 1e-6) if np.linalg.norm(hz) > 1e-4 else np.array([1. if n[0] == 'l' else -1., 0, 0]); y = c + hz * math.sqrt(max(0, .135 ** 2 - (fl - c[2]) ** 2)); y[2] = fl
            s[n] = (y, vv, g); p[n] = y * (1 - hold) + g * hold; o = n[0]
            j = float(np.linalg.norm(p[n] - S)); a_, b_ = np.linalg.norm(HEAD[sd + a1] - HEAD[sd + a0]), np.linalg.norm(HEAD[sd + a2] - HEAD[sd + a1]); pn = o + ('kn' if leg else 'el')
            for _ in range(4):   # cotovelo e joelho também não
                K, _e = ik(S, p[n], a_, b_, p[pn])
                if K[2] > (.075 if leg else .05): break
                p[pn] = nz(p[pn]) + np.array([0, 0, .45])
            fore = nz(p[n] - K); lag = vv - v; m = np.linalg.norm(lag); lag = lag / max(m, 1e-6) * min(m, 7)
            if leg:
                fd = nz(p[o + 'fd']) - lag * .05; hf = np.linalg.norm(HEAD[sd + 'ToeBase'] - HEAD[sd + 'Foot']); fd = nz(fd); low = (.03 - p[n][2]) / hf
                if fd[2] < low: fd = nz(np.array([fd[0], fd[1], 0]) + 1e-4) * math.sqrt(max(0, 1 - low * low)) + np.array([0, 0, low]) if low > -1 else fd
                p[o + 'fd'] = fd
            else:
                f = nz(nz(p[o + 'f']) + fore * .55 * (1 - hold) - lag * .05); near = (1 - sm(.05, .20, p[n][2])) * (1 - hold)
                if near > 0: f = nz(f * np.array([1, 1, 1 - near]) + 1e-5); nn = np.asarray(p[o + 'n'], float); p[o + 'n'] = nz(nn * np.array([1 - .8 * near, 1 - .8 * near, 1]) + np.array([0, 0, .3 * near * (1 if nn[2] > 0 else -1)]))
                p[o + 'f'] = f
        return p
    FR = {}; dt = 1 / HZ; step(T0, dt)
    for i in range(int(round((END - T0) * HZ)) + 1):
        r = step(T0 + i * dt, dt)
        if i % (HZ // FPS) == 0: FR[i // (HZ // FPS)] = {k_: np.array(v_, float) if not isinstance(v_, (int, float)) else v_ for k_, v_ in r.items()}
    bake('Arremesso', lambda t: dict(FR[min(len(FR) - 1, int(round(t * FPS)))]), END - T0); SHOTS = [('Arremesso', t - T0) for t in (5.7, 6.1, 6.6, 7.6, 9.0, 9.8, 10.1, 10.2, 10.3, 10.45, 10.6, 10.75, 10.86, 10.95, 11.05, 11.15, 11.3, 11.45, 11.7, 12.0, 12.55, 13.1, 13.4, 13.8, 14.5)] + [s for s in SHOTS if s[0] == 'Scream'][:3]
